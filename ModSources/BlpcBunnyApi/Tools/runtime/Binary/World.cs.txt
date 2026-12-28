using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    private MethodReference WorldMethod(string name) => mod.ImportReference(libraries[1]
        .GetType("BunnyLoader.Interop.DesktopWorld").Methods.Single(m => m.Name == name));

    private bool RewriteWorld(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (ins.OpCode.Code is not (Code.Call or Code.Callvirt) || call.HasGenericParameters ||
            ins.Previous?.OpCode.OpCodeType == OpCodeType.Prefix) return false;
        if (owner.FullName == "Terraria.ID.TileID/Sets/RoomNeeds" && !call.HasThis && !call.HasParameters &&
            call.Name is "get_CountsAsChair" or "get_CountsAsDoor" or "get_CountsAsTable" or "get_CountsAsTorch" &&
            call.ReturnType.FullName == ArrayName + "<System.Boolean>&") {
            var field = owner.Fields.FirstOrDefault(f => f.Name == call.Name[4..] && f.IsPublic && f.IsStatic &&
                !f.IsInitOnly && f.FieldType.FullName == "System.Int32[]");
            var index = ins.Next;
            if (index?.OpCode == OpCodes.Ldarg_0 && index.Next?.OpCode == OpCodes.Call &&
                index.Next.Operand is MethodReference getter && getter.HasThis && getter.Name == "get_Type" && !getter.HasParameters)
                index = index.Next;
            else if (index == null || index.OpCode.StackBehaviourPop != StackBehaviour.Pop0 ||
                index.OpCode.StackBehaviourPush is not (StackBehaviour.Pushi or StackBehaviour.Push1)) return false;
            var slot = index.Next;
            if (field == null || slot?.OpCode != OpCodes.Call || slot.Operand is not MethodReference access ||
                !access.HasThis || access.Name != "get_Item" || access.DeclaringType.FullName + "&" != call.ReturnType.FullName ||
                access.Parameters.Count != 1 || access.Parameters[0].ParameterType.MetadataType != MetadataType.Int32 ||
                !access.ReturnType.IsByReference) return false;
            var use = slot.Next;
            bool read = use?.OpCode == OpCodes.Ldind_U1;
            if (!read) {
                if (use?.OpCode.Code is not (Code.Ldc_I4_0 or Code.Ldc_I4_1) || use.Next?.OpCode != OpCodes.Stind_I1) return false;
                use = use.Next;
            }
            var span = new HashSet<Instruction>();
            for (var i = use; i != ins; i = i.Previous) span.Add(i);
            if (!IsSoundExpression(body, span)) return false;
            ins.OpCode = OpCodes.Ldsflda;
            ins.Operand = mod.ImportReference(field);
            slot.OpCode = OpCodes.Nop;
            slot.Operand = null;
            use.OpCode = OpCodes.Call;
            use.Operand = WorldMethod(read ? "IsRoomTile" : "SetRoomTile");
            return true;
        }
        if (owner.FullName == "Terraria.Player" && call.HasThis && !call.HasParameters && wrappers.Contains(owner.FullName)) {
            var (name, type, read, write) = call.Name switch {
                "get_statDefense" => ("Defense", "System.Int32&", Code.Ldind_I4, Code.Stind_I4),
                "get_arrowDamage" => ("Arrows", "System.Single&", Code.Ldind_R4, Code.Stind_R4),
                "get_accFlipper" => ("Flipper", "System.Boolean&", Code.Ldind_U1, Code.Stind_I1),
                _ => (null, null, Code.Nop, Code.Nop)
            };
            if (name == null || call.ReturnType.FullName != type) return false;
            bool compound = ins.Next?.OpCode == OpCodes.Dup && ins.Next.Next?.OpCode.Code == read;
            var use = FindRefAccess(body, compound ? ins.Next : ins, null, read, write);
            if (compound) {
                // Replace the read, then follow the remaining copy of the address
                // through the arithmetic up to the matching store.
                var load = ins.Next.Next;
                if (use != load || GraphicsBranchInto(body, ins.Next, load)) return false;
                var store = FindRefAccess(body, load, null, read, write, 1);
                if (store == null || store.OpCode.Code != write) return false;
                load.OpCode = OpCodes.Call;
                load.Operand = WorldMethod(name);
                use = store;
            }
            if (use == null) return false;
            ins.OpCode = OpCodes.Nop;
            ins.Operand = null;
            use.Operand = WorldMethod((use.OpCode.Code == read ? "" : "Set") + name);
            use.OpCode = OpCodes.Call;
            return true;
        }
        string helper = (owner.FullName, call.Name) switch {
            ("Terraria.ModLoader.Mod", "get_Folder") => "Folder",
            ("Terraria.Utils", "CoinsSplit") => "CoinsSplit",
            ("Terraria.Localization.Language", "FindAll") => "FindAll",
            ("Terraria.RecipeGroup", "Register") => "Register",
            ("Terraria.Recipe", "get_requiredItem") => "Ingredients",
            ("Terraria.DelegateMethods", "get_CutTiles") => "CutTiles",
            ("Terraria.ModLoader.ModTile" or "Terraria.ModLoader.ModWall", "AddMapEntry") => "Map",
            ("Terraria.ObjectData.TileObjectData", "set_AnchorAlternateTiles" or "set_AnchorValidTiles" or "set_AnchorInvalidTiles") => call.Name[4..],
            ("Terraria.DataStructures.SettingsForCharacterPreview", "WithCode") => "WithCode",
            _ => null
        };
        if (helper == null) return false;
        var args = call.Parameters.Select(p => p.ParameterType.FullName);
        if (call.HasThis) args = args.Prepend(owner.FullName + (owner.IsValueType || wrappers.Contains(owner.FullName) ? "&" : ""));
        var result = call.ReturnType is ByReferenceType address ? address.ElementType : call.ReturnType;
        var target = libraries[1].GetType("BunnyLoader.Interop.DesktopWorld").Methods.SingleOrDefault(m =>
            m.Name == helper && m.ReturnType.FullName == result.FullName && m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(args));
        if (target == null) return false;
        if (call.ReturnType.IsByReference) {
            var next = ins.Next;
            if (next == null || !(next.OpCode == OpCodes.Ldobj || next.OpCode == OpCodes.Call &&
                next.Operand is MethodReference reader && reader.Name == "GetEnumerator")) return false;
            var local = new VariableDefinition(result);
            body.Variables.Add(local);
            var il = body.GetILProcessor();
            il.InsertAfter(ins, il.Create(OpCodes.Ldloca, local));
            il.InsertAfter(ins, il.Create(OpCodes.Stloc, local));
        }
        ins.OpCode = OpCodes.Call;
        ins.Operand = mod.ImportReference(target);
        return true;
    }
}
