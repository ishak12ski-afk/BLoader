using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    private const string GameInterface = "BunnyLoader.Interop.IGameObject";
    private MethodReference Identity(string name) => mod.ImportReference(libraries[1].GetType("BunnyLoader.Interop.DesktopIdentity")
        .Methods.Single(m => m.Name == name));

    private bool RewriteIdentityField(MethodBody body, Instruction ins, FieldReference field, TypeDefinition type)
    {
        if (ins.OpCode != OpCodes.Ldfld || field.Name != "Pointer" || field.FieldType.MetadataType != MetadataType.IntPtr ||
            !(wrappers.Contains(type.FullName) || type.Interfaces.Any(i => i.InterfaceType.FullName == GameInterface))) return false;
        var source = GraphicsValueSource(body, ins.Previous);
        bool address = ins.Previous?.OpCode.Code is Code.Ldloca or Code.Ldloca_S or Code.Ldarga or Code.Ldarga_S or
            Code.Ldflda or Code.Ldsflda or Code.Ldelema || source is ByReferenceType;
        if (!address && source?.FullName != field.DeclaringType.FullName) return false;
        var steps = new List<Instruction>();
        if (address) steps.Add(type.IsValueType ? Instruction.Create(OpCodes.Ldobj, field.DeclaringType) : Instruction.Create(OpCodes.Ldind_Ref));
        if (type.IsValueType) steps.Add(Instruction.Create(OpCodes.Box, field.DeclaringType));
        steps.Add(Instruction.Create(OpCodes.Call, Identity("Id")));
        return EmitGraphics(body, ins, steps);
    }

    private bool RewriteIdentity(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (owner.FullName == GameInterface && call.Name == "get_Pointer" && !call.HasParameters &&
            call.HasThis && call.ReturnType.MetadataType == MetadataType.IntPtr && ins.OpCode.Code is Code.Call or Code.Callvirt) {
            if (ins.Previous?.OpCode == OpCodes.Constrained && ins.Previous.Operand is TypeReference constrained) {
                if (GraphicsBranchInto(body, ins)) return false;
                ins.Previous.OpCode = OpCodes.Ldobj;
                ins.OpCode = OpCodes.Box;
                ins.Operand = constrained;
                body.GetILProcessor().InsertAfter(ins, Instruction.Create(OpCodes.Call, Identity("Id")));
            } else {
                ins.OpCode = OpCodes.Call;
                ins.Operand = Identity("Id");
            }
            return true;
        }
        if (!wrappers.Contains(owner.FullName) || call.Name != ".ctor" || !call.HasThis || call.Parameters.Count != 1 ||
            call.Parameters[0].ParameterType.MetadataType != MetadataType.IntPtr || ins.OpCode.Code is not (Code.Newobj or Code.Call)) return false;
        var target = new GenericInstanceMethod(Identity(ins.OpCode == OpCodes.Newobj ? "Resolve" : "Assign"));
        target.GenericArguments.Add(call.DeclaringType);
        ins.OpCode = OpCodes.Call;
        ins.Operand = target;
        return true;
    }

    private static bool ManagedArrayElement(GenericParameter p, IEnumerable<TypeReference> uses,
        IEnumerable<MethodDefinition> bodies)
    {
        if (!p.HasNotNullableValueTypeConstraint || !uses.Any(t =>
            t is GenericInstanceType g && g.ElementType.FullName == ArrayName &&
            g.GenericArguments.Count == 1 && g.GenericArguments[0] == p)) return false;
        // GameArray on PC can hold reference types. Never relax a constraint
        // used for native memory access or calculations with the element size.
        return bodies.All(m => !m.IsPInvokeImpl && !m.ReturnType.IsPointer &&
            !m.Parameters.Any(a => a.ParameterType.IsPointer) && (!m.HasBody ||
            !m.Body.Variables.Any(v => v.VariableType.IsPointer || v.IsPinned) &&
            !m.Body.Instructions.Any(i => i.OpCode.Code is Code.Sizeof or Code.Localloc or
                Code.Cpblk or Code.Initblk or Code.Calli or Code.Conv_U or Code.Conv_I || i.Operand is PointerType)));
    }

    // Change only optionals that would become illegal Nullable<class>. Preserve
    // CLR Nullable for value types including vectors, colors and tile coordinates.
    private void AdaptReferences(MethodDefinition[] methods, MemberReference[] members)
    {
        var relaxed = new HashSet<GenericParameter>();
        void Relax(GenericParameter p)
        {
            relaxed.Add(p);
            p.HasNotNullableValueTypeConstraint = false;
            p.HasDefaultConstructorConstraint = false;
            foreach (var c in p.Constraints.Where(c => c.ConstraintType.GetElementType().FullName is GameInterface or "System.ValueType").ToArray())
                p.Constraints.Remove(c);
            foreach (var a in p.CustomAttributes.Where(a => a.AttributeType.FullName == "System.Runtime.CompilerServices.IsUnmanagedAttribute").ToArray())
                p.CustomAttributes.Remove(a);
        }
        // Iterator state machines capture GameArray<T> in fields and repeat
        // the method's unmanaged constraint on their own type parameter.
        foreach (var t in mod.GetTypes().Where(t => t.HasGenericParameters))
            foreach (var p in t.GenericParameters)
                if (ManagedArrayElement(p, t.Fields.Select(f => f.FieldType), t.Methods)) Relax(p);
        foreach (var method in methods) {
            foreach (var p in method.GenericParameters) {
                if (p.Constraints.Any(c => c.ConstraintType.FullName == GameInterface) ||
                    ManagedArrayElement(p, method.Parameters.Select(a => a.ParameterType), new[] { method })) Relax(p);
            }
            foreach (var p in method.Parameters)
                if (p.ParameterType.FullName == GameInterface) p.ParameterType = mod.TypeSystem.Object;
        }
        var optional = libraries[1].GetType("BunnyLoader.Interop.DesktopOptional`1");
        var converted = new Dictionary<TypeReference, TypeReference>();
        TypeReference Fix(TypeReference type)
        {
            if (type == null || type is not TypeSpecification spec) return type;
            if (converted.TryGetValue(type, out var previous)) return previous;
            TypeReference result = type;
            if (type is GenericInstanceType g) {
                for (int i = 0; i < g.GenericArguments.Count; i++) g.GenericArguments[i] = Fix(g.GenericArguments[i]);
                if (g.ElementType.FullName == "System.Nullable`1" && g.GenericArguments.Count == 1 &&
                    (wrappers.Contains(g.GenericArguments[0].FullName) || g.GenericArguments[0] is GenericParameter p && relaxed.Contains(p))) {
                    var replacement = new GenericInstanceType(mod.ImportReference(optional));
                    replacement.GenericArguments.Add(g.GenericArguments[0]);
                    result = replacement;
                    rewrites++;
                }
            } else if (Fix(spec.ElementType) is {} element && element != spec.ElementType) {
                if (spec is ByReferenceType) result = new ByReferenceType(element);
                else if (spec is ArrayType { IsVector: true }) result = new ArrayType(element);
                else errors.Add("optional " + spec.FullName);
            }
            return converted[type] = result;
        }
        var processed = new HashSet<MemberReference>();
        void Member(MemberReference member)
        {
            if (member == null || !processed.Add(member)) return;
            if (member is GenericInstanceMethod gm) {
                Member(gm.ElementMethod);
                for (int i = 0; i < gm.GenericArguments.Count; i++) gm.GenericArguments[i] = Fix(gm.GenericArguments[i]);
                return;
            }
            if (member is not MethodDefinition && member is not FieldDefinition && member.DeclaringType is TypeSpecification)
                member.DeclaringType = Fix(member.DeclaringType);
            if (member is MethodReference method) {
                method.ReturnType = Fix(method.ReturnType);
                foreach (var p in method.Parameters) p.ParameterType = Fix(p.ParameterType);
            } else if (member is FieldReference field) field.FieldType = Fix(field.FieldType);
        }
        foreach (var type in mod.GetTypes()) {
            if (type.BaseType != null) type.BaseType = Fix(type.BaseType);
            foreach (var f in type.Fields) Member(f);
            foreach (var p in type.Properties) p.PropertyType = Fix(p.PropertyType);
            foreach (var e in type.Events) e.EventType = Fix(e.EventType);
        }
        foreach (var m in members) Member(m);
        foreach (var method in methods) {
            Member(method);
            if (!method.HasBody) continue;
            foreach (var local in method.Body.Variables) local.VariableType = Fix(local.VariableType);
            foreach (var ins in method.Body.Instructions) {
                if (ins.Operand is TypeReference tr) ins.Operand = Fix(tr);
                else if (ins.Operand is MemberReference mr) Member(mr);
            }
        }
    }

    private bool RewriteRuntime(MethodBody body, Instruction ins)
    {
        if (RewriteByRef(body, ins)) return true;
        if (ins.OpCode == OpCodes.Constrained && ins.Operand is TypeReference type && ins.Next?.OpCode == OpCodes.Callvirt &&
            ins.Next.Operand is MethodReference next && next.HasThis && !next.HasParameters) {
            if (wrappers.Contains(type.FullName) && next.DeclaringType.FullName == "System.Object" && next.Name is "ToString" or "GetHashCode") {
                ins.OpCode = OpCodes.Ldind_Ref;
                ins.Operand = null;
                return true;
            }
            // The .NET 10 Span enumerator implements IDisposable. The .NET 8
            // version has no resources and no Dispose method or interface slot.
            if (type.GetElementType().FullName is "System.Span`1/Enumerator" or "System.ReadOnlySpan`1/Enumerator" &&
                next.FullName == "System.Void System.IDisposable::Dispose()" && !GraphicsBranchInto(body, ins.Next)) {
                ins.OpCode = OpCodes.Pop;
                ins.Operand = null;
                ins.Next.OpCode = OpCodes.Nop;
                ins.Next.Operand = null;
                return true;
            }
        }
        if (ins.OpCode == OpCodes.Call && ins.Operand is MethodReference call && call.DeclaringType.FullName == "Terraria.On_Gore" &&
            call.Name is "add_NewGore" or "remove_NewGore" && !call.HasThis && call.Parameters.Count == 1) {
            var method = libraries.Select(l => l.GetType("Terraria.On_Gore")).FirstOrDefault(t => t != null)?.Methods.SingleOrDefault(m =>
                m.IsStatic && m.IsPublic && m.Name == call.Name + "_Vector2_Vector2_int_float" && m.Parameters.Count == 1 &&
                m.Parameters[0].ParameterType.FullName == call.Parameters[0].ParameterType.FullName);
            if (method == null) return false;
            ins.Operand = mod.ImportReference(method);
            return true;
        }
        return false;
    }
}
