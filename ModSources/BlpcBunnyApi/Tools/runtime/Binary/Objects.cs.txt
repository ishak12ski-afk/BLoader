using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    private static TypeReference CloseType(TypeReference type, MethodReference call)
    {
        if (!type.ContainsGenericParameter) return type;
        if (type is GenericParameter p) {
            if (p.Type == GenericParameterType.Method && call is GenericInstanceMethod method)
                return method.GenericArguments[p.Position];
            if (p.Type == GenericParameterType.Type && call.DeclaringType is GenericInstanceType parent)
                return parent.GenericArguments[p.Position];
        }
        if (type is ByReferenceType address && CloseType(address.ElementType, call) is {} element)
            return new ByReferenceType(element);
        return null;
    }

    // Mobile getter returns a ref. A copy is safe for a value read or dereferencing a PC object.
    private bool CanReadCopy(Instruction ins, TypeReference type)
    {
        if (ins.Next == null) return false;
        if (ins.Next.OpCode.Code is Code.Ldobj or Code.Ldind_I or Code.Ldind_I1 or Code.Ldind_U1 or
            Code.Ldind_I2 or Code.Ldind_U2 or Code.Ldind_I4 or Code.Ldind_U4 or Code.Ldind_I8 or
            Code.Ldind_R4 or Code.Ldind_R8 or Code.Ldind_Ref or Code.Ldfld) return true;
        return wrappers.Contains(type.FullName) && ins.Next.OpCode.Code is not (Code.Stobj or Code.Initobj or Code.Stind_Ref or Code.Ret);
    }

    private bool RewriteField(Instruction ins, FieldReference field, TypeDefinition owner)
    {
        var direct = field.Resolve();
        if (direct != null && direct.IsPublic) return true;
        // FNA exposes color channels and tML exposes several tile settings as properties.
        bool write = ins.OpCode.Code is Code.Stfld or Code.Stsfld;
        if (!write && ins.OpCode.Code is not (Code.Ldfld or Code.Ldsfld)) return false;
        bool isStatic = ins.OpCode.Code is Code.Stsfld or Code.Ldsfld;
        var property = Hierarchy(owner).SelectMany(t => t.Properties).FirstOrDefault(p => p.Name == field.Name &&
            p.PropertyType.FullName == field.FieldType.FullName && !p.HasParameters);
        var accessor = write ? property?.SetMethod : property?.GetMethod;
        if (accessor == null || !accessor.IsPublic || accessor.IsStatic != isStatic || wrappers.Contains(owner.FullName)) return false;
        ins.OpCode = isStatic || owner.IsValueType ? OpCodes.Call : OpCodes.Callvirt;
        ins.Operand = mod.ImportReference(accessor);
        rewrites++;
        return true;
    }

    private bool RewriteNullable(Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (owner.FullName != "System.Nullable`1" || ins.OpCode != OpCodes.Call || call.HasThis ||
            call.Name != "op_Implicit" || call.Parameters.Count != 1 || call.DeclaringType is not GenericInstanceType nullable) return false;
        var from = call.Parameters[0].ParameterType;
        if (from is GenericParameter parameter && call.ReturnType.GetElementType().FullName == owner.FullName) {
            var constructor = new MethodReference(".ctor", mod.TypeSystem.Void, nullable) { HasThis = true };
            constructor.Parameters.Add(new ParameterDefinition(parameter));
            ins.OpCode = OpCodes.Newobj;
            ins.Operand = constructor;
        } else if (from.FullName == call.ReturnType.FullName) {
            ins.OpCode = OpCodes.Nop;
            ins.Operand = null;
        } else return false;
        return true;
    }

    private bool RewriteObject(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (ins.OpCode.Code is not (Code.Call or Code.Callvirt) || owner.IsValueType) return false;
        var il = body.GetILProcessor();
        bool wrapper = wrappers.Contains(owner.FullName);
        if (wrapper && call.HasThis && call.Name == "get_IsNull" && !call.HasParameters && call.ReturnType.MetadataType == MetadataType.Boolean) {
            ins.OpCode = OpCodes.Ldind_Ref;
            ins.Operand = null;
            il.InsertAfter(ins, il.Create(OpCodes.Ceq));
            il.InsertAfter(ins, il.Create(OpCodes.Ldnull));
            return true;
        }
        if (call.HasThis) return false;
        if (wrapper && (call.Name == "op_Equality" || call.Name == "op_Inequality") && call.Parameters.Count == 2 &&
            call.Parameters.All(p => p.ParameterType.GetElementType().FullName == owner.FullName) && call.ReturnType.MetadataType == MetadataType.Boolean) {
            ins.OpCode = OpCodes.Ceq;
            ins.Operand = null;
            if (call.Name == "op_Inequality") {
                il.InsertAfter(ins, il.Create(OpCodes.Ceq));
                il.InsertAfter(ins, il.Create(OpCodes.Ldc_I4_0));
            }
            return true;
        }
        if (call.Parameters.Count == 1 && call.Name == "op_Implicit" && call.Parameters[0].ParameterType.FullName == owner.FullName) {
            if (call.ReturnType.FullName == "BunnyLoader.Interop.GameObject") {
                var ctor = mapped[call.ReturnType.FullName].Methods.Single(m => m.IsConstructor && !m.IsStatic &&
                    m.Parameters.Count == 1 && m.Parameters[0].ParameterType.MetadataType == MetadataType.Object);
                ins.OpCode = OpCodes.Newobj;
                ins.Operand = mod.ImportReference(ctor);
                return true;
            }
            if (Hierarchy(owner).Any(t => t.FullName == call.ReturnType.FullName ||
                t.Interfaces.Any(i => i.InterfaceType.FullName == call.ReturnType.FullName))) {
                ins.OpCode = OpCodes.Nop;
                ins.Operand = null;
                return true;
            }
        }
        if (call.Parameters.Count == 1 && call.Parameters[0].ParameterType.FullName == "BunnyLoader.Interop.GameObject" &&
            ((call.Name == "Is" && call.ReturnType.MetadataType == MetadataType.Boolean) ||
             (call.Name == "From" && call.ReturnType.FullName == owner.FullName))) {
            var box = mapped["BunnyLoader.Interop.GameObject"];
            var local = new VariableDefinition(mod.ImportReference(box));
            body.Variables.Add(local);
            ins.OpCode = OpCodes.Stloc;
            ins.Operand = local;
            if (call.Name == "Is") {
                il.InsertAfter(ins, il.Create(OpCodes.Cgt_Un));
                il.InsertAfter(ins, il.Create(OpCodes.Ldnull));
            }
            il.InsertAfter(ins, il.Create(call.Name == "Is" ? OpCodes.Isinst : OpCodes.Castclass, mod.ImportReference(owner)));
            il.InsertAfter(ins, il.Create(OpCodes.Call, mod.ImportReference(box.Properties.Single(p => p.Name == "ManagedValue").GetMethod)));
            il.InsertAfter(ins, il.Create(OpCodes.Ldloca, local));
            return true;
        }
        if (wrapper && call.Name == "New" && !call.HasParameters && call.ReturnType.FullName == owner.FullName &&
            owner.Methods.FirstOrDefault(m => m.IsConstructor && m.IsPublic && !m.IsStatic && !m.HasParameters) is {} constructor) {
            ins.OpCode = OpCodes.Newobj;
            ins.Operand = mod.ImportReference(constructor);
            return true;
        }
        return false;
    }
}
