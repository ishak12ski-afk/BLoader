using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    private static bool GraphicsBranchInto(MethodBody body, params Instruction[] steps)
    {
        bool Inside(Instruction step) => step != null && steps.Contains(step);
        return body.Instructions.Any(i => i.Operand is Instruction jump && Inside(jump) ||
            i.Operand is Instruction[] jumps && jumps.Any(Inside)) ||
            body.ExceptionHandlers.Any(h => Inside(h.TryStart) || Inside(h.TryEnd) || Inside(h.HandlerStart) ||
                Inside(h.HandlerEnd) || Inside(h.FilterStart));
    }

    private bool BindGraphics(MethodBody body, Instruction ins, MethodReference call, string helper,
        bool readBool = false, bool dropLast = false)
    {
        if (call.HasGenericParameters || call is GenericInstanceMethod) return false;
        var args = call.Parameters.Select(p => p.ParameterType.FullName);
        if (dropLast) args = args.SkipLast(1);
        if (call.HasThis) args = args.Prepend(call.DeclaringType.FullName + "&");
        var result = readBool ? "System.Boolean" : call.ReturnType.FullName;
        var target = libraries[1].GetType("BunnyLoader.Interop.DesktopGraphics")?.Methods.FirstOrDefault(m =>
            m.IsStatic && m.IsPublic && m.Name == helper && m.ReturnType.FullName == result &&
            m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(args));
        if (target == null) return false;
        var steps = new List<Instruction>();
        if (dropLast) steps.Add(Instruction.Create(OpCodes.Pop));
        steps.Add(Instruction.Create(OpCodes.Call, mod.ImportReference(target)));
        if (readBool) {
            if (call.ReturnType.FullName != "System.Boolean&" || ins.Next?.OpCode != OpCodes.Ldind_U1 ||
                GraphicsBranchInto(body, ins.Next)) return false;
            ins.Next.OpCode = OpCodes.Nop;
            ins.Next.Operand = null;
        }
        return EmitGraphics(body, ins, steps);
    }

    private bool RewriteBatch(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        switch (call.Name) {
            case "Begin" or "End":
                return BindGraphics(body, ins, call, call.Name);
            case "Draw" when call.Parameters.Count == 9 && call.Parameters[3].ParameterType.FullName == "Terraria.Graphics.VertexColors&":
                var buffer = libraries[0].GetType("Terraria.DataStructures.SpriteDrawBuffer");
                bool Field(TypeDefinition t, string name, string type) => t != null && t.Fields.Any(f =>
                    !f.IsStatic && f.Name == name && f.FieldType.FullName == type);
                const string graphics = "Microsoft.Xna.Framework.Graphics.";
                if (!Field(owner, "beginCalled", "System.Boolean") || !Field(owner, "sortMode", graphics + "SpriteSortMode") ||
                    !Field(owner, "customEffect", graphics + "Effect") || !Field(buffer, "vertexBuffer", graphics + "DynamicVertexBuffer") ||
                    !Field(buffer, "indexBuffer", graphics + "IndexBuffer") || !owner.Methods.Any(m => !m.IsStatic &&
                        m.Name == "FlushBatch" && !m.HasParameters && m.ReturnType.MetadataType == MetadataType.Void)) return false;
                return BindGraphics(body, ins, call, "DrawGradient");
            case "get__beginCalled" when owner.Fields.Any(f => !f.IsStatic && f.Name == "beginCalled" &&
                    f.FieldType.MetadataType == MetadataType.Boolean):
                return BindGraphics(body, ins, call, "BeginCalled", readBool: true);
            case "get_BatchDeffered":
                return BindGraphics(body, ins, call, "BatchDeffered", readBool: true);
            default: return false;
        }
    }

    private bool RewriteChat(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        // Only the default mobile width and text options have desktop equivalents.
        // A branch directly to the call could supply a different value.
        if (call.HasGenericParameters || call is GenericInstanceMethod || ins.Previous == null) return false;
        var last = ins.Previous;
        if (call.Name == "ParseMessage" && call.Parameters.Count == 3 &&
            call.Parameters[2].ParameterType.MetadataType == MetadataType.Single && last.OpCode == OpCodes.Ldc_R4 &&
            last.Operand is float width && width == -1f && !GraphicsBranchInto(body, ins))
            return BindGraphics(body, ins, call, "ParseMessage", dropLast: true);
        if (call.Name != "DrawColorCodedString" || call.Parameters.Count != 11 ||
            call.ReturnType.MetadataType != MetadataType.Void || call.Parameters[10].ParameterType.MetadataType != MetadataType.Int32 ||
            !(last.OpCode == OpCodes.Ldc_I4_S && last.Operand is sbyte s && s == 100 ||
              last.OpCode == OpCodes.Ldc_I4 && last.Operand is int n && n == 100) || GraphicsBranchInto(body, ins)) return false;
        var args = call.Parameters.Take(10).Select(p => p.ParameterType.FullName);
        var draw = owner.Methods.FirstOrDefault(m => m.Name == call.Name && m.IsPublic && m.IsStatic &&
            m.ReturnType.FullName == VectorType && m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(args));
        if (draw == null) return false;
        return EmitGraphics(body, ins, new[] {
            Instruction.Create(OpCodes.Pop), Instruction.Create(OpCodes.Call, mod.ImportReference(draw)),
            Instruction.Create(OpCodes.Pop)
        });
    }

    private bool RewriteUiField(MethodBody body, Instruction ins, FieldReference field)
    {
        if (ins.OpCode != OpCodes.Ldfld || ins.Previous?.OpCode.OpCodeType == OpCodeType.Prefix ||
            !mapped.TryGetValue(field.DeclaringType.FullName, out var owner)) return false;
        if (owner.FullName == "Terraria.ModLoader.DrawableTooltipLine" && field.Name == "Font" &&
            field.FieldType.FullName == "BunnyLoader.Interop.GameObject" && mapped.TryGetValue(field.FieldType.FullName, out var box)) {
            var font = owner.Fields.FirstOrDefault(f => f.Name == field.Name && f.IsPublic && !f.IsStatic &&
                f.FieldType.FullName == "ReLogic.Graphics.DynamicSpriteFont");
            var ctor = box.Methods.FirstOrDefault(m => m.IsPublic && !m.IsStatic && m.IsConstructor &&
                m.Parameters.Count == 1 && m.Parameters[0].ParameterType.MetadataType == MetadataType.Object);
            if (font == null || ctor == null) return false;
            return EmitGraphics(body, ins, new[] {
                Instruction.Create(OpCodes.Ldfld, mod.ImportReference(font)),
                Instruction.Create(OpCodes.Newobj, mod.ImportReference(ctor))
            });
        }
        if (owner.FullName != "Terraria.UI.UIElement" || field.Name != "Elements" ||
            field.FieldType.FullName != "System.Collections.Generic.List`1<Terraria.UI.UIElement>") return false;
        // tML's public Children returns this exact protected List. Do not materialize
        // a copy, and reject a backend returning a different enumerable.
        var getter = owner.Methods.FirstOrDefault(m => m.Name == "get_Children" && m.IsPublic && !m.IsStatic &&
            !m.HasParameters && m.HasBody && m.ReturnType.FullName == "System.Collections.Generic.IEnumerable`1<Terraria.UI.UIElement>");
        var il = getter?.Body.Instructions.Where(i => i.OpCode != OpCodes.Nop).ToArray();
        if (il == null || il.Length != 3 || il[0].OpCode != OpCodes.Ldarg_0 || il[1].OpCode != OpCodes.Ldfld ||
            il[1].Operand is not FieldReference source || source.FullName != field.FullName || il[2].OpCode != OpCodes.Ret) return false;
        return EmitGraphics(body, ins, new[] {
            Instruction.Create(OpCodes.Callvirt, mod.ImportReference(getter)),
            Instruction.Create(OpCodes.Castclass, field.FieldType)
        });
    }

    private bool RewriteDrawLayer(MethodBody body, Instruction ins, MethodReference call)
    {
        // ModProjectile.Projectile has already been lowered to a desktop getter,
        // followed by stloc and ldloca on the managed projectile reference.
        var receiver = ins.Previous;
        var value = ins.Next;
        if (call.HasParameters || call.HasGenericParameters || call.ReturnType.FullName != "System.Int32&" ||
            receiver?.OpCode != OpCodes.Ldloca || receiver.Previous?.OpCode != OpCodes.Stloc ||
            receiver.Operand != receiver.Previous.Operand || receiver.Previous.Previous?.Operand is not MethodReference getter ||
            getter.Name != "get_Projectile" || getter.DeclaringType.FullName != "Terraria.ModLoader.ModProjectile" ||
            value?.OpCode.Code is not (Code.Ldc_I4_1 or Code.Ldc_I4_2 or Code.Ldc_I4_3 or Code.Ldc_I4_4 or
                Code.Ldc_I4_5 or Code.Ldc_I4_7 or Code.Ldc_I4_8) || value.Next?.OpCode != OpCodes.Stind_I4 ||
            GraphicsBranchInto(body, ins, value, value.Next)) return false;
        var target = libraries[1].GetType("BunnyLoader.Interop.MobileProjectileLayers")?.Methods.FirstOrDefault(m =>
            m.Name == "SetLayer" && m.IsPublic && m.IsStatic && m.ReturnType.MetadataType == MetadataType.Void &&
            m.Parameters.Count == 2 && m.Parameters[0].ParameterType.FullName == "Terraria.Projectile&" &&
            m.Parameters[1].ParameterType.MetadataType == MetadataType.Int32);
        if (target == null) return false;
        ins.OpCode = OpCodes.Nop;
        ins.Operand = null;
        value.Next.OpCode = OpCodes.Call;
        value.Next.Operand = mod.ImportReference(target);
        return true;
    }

    private bool RewriteTileMerge(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        // Translate the outer indexing operation to a direct row read. Each row
        // view accesses tML's live bool[], without copying the entire jagged array.
        const string rowName = ArrayName + "<System.Boolean>";
        const string tableName = ArrayName + "<" + rowName + ">";
        if (call.HasParameters || call.ReturnType.FullName != tableName + "&" ||
            !mapped.TryGetValue(ArrayName, out var bridge)) return false;
        var table = owner.Fields.FirstOrDefault(f => f.Name == "tileMerge" && f.IsPublic && f.IsStatic &&
            f.FieldType.FullName == "System.Boolean[][]");
        var ctor = bridge.Methods.FirstOrDefault(m => m.IsPublic && !m.IsStatic && m.IsConstructor && m.Parameters.Count == 1 &&
            m.Parameters[0].ParameterType is ArrayType { IsVector: true, ElementType: GenericParameter { Position: 0 } });
        if (table == null || ctor == null) return false;
        var tile = ins.Next;
        var type = tile?.Next;
        var index = type?.Next;
        bool Indexer(Instruction i, string name) => i?.OpCode == OpCodes.Call && i.Operand is MethodReference method &&
            method.HasThis && method.Name == "get_Item" && method.DeclaringType.FullName == name &&
            method.ReturnType is ByReferenceType { ElementType: GenericParameter { Position: 0 } } &&
            method.Parameters.Count == 1 && method.Parameters[0].ParameterType.MetadataType == MetadataType.Int32;
        if (tile?.OpCode != OpCodes.Ldarg_0 || type?.OpCode != OpCodes.Call || type.Operand is not MethodReference getter ||
            getter.Name != "get_Type" || !getter.HasThis || getter.HasParameters || getter.ReturnType.MetadataType != MetadataType.UInt16 ||
            !Indexer(index, tableName) || GraphicsBranchInto(body, tile, type, index)) return false;
        var use = index.Next;
        if (use?.OpCode == OpCodes.Ldobj && use.Operand is TypeReference value && value.FullName == rowName) {
            if (GraphicsBranchInto(body, use)) return false;
        } else if (use == null || !Indexer(use.Next, rowName) || GraphicsBranchInto(body, use, use.Next) ||
            !(use.OpCode.Code is Code.Ldc_I4 or Code.Ldc_I4_S || use.OpCode == OpCodes.Call &&
                use.Operand is MethodReference id && !id.HasThis && !id.HasParameters && id.ReturnType.MetadataType == MetadataType.Int32))
            return false;
        var row = ((GenericInstanceType)((ByReferenceType)call.ReturnType).ElementType).GenericArguments[0];
        var host = mod.ImportReference(ctor);
        host.DeclaringType = row;
        var local = GraphicsLocal(body, row);
        ins.OpCode = OpCodes.Ldsfld;
        ins.Operand = mod.ImportReference(table);
        return EmitGraphics(body, index, new[] {
            Instruction.Create(OpCodes.Ldelem_Ref), Instruction.Create(OpCodes.Newobj, host),
            Instruction.Create(OpCodes.Stloc, local), Instruction.Create(OpCodes.Ldloca, local)
        });
    }
}
