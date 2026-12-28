using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    private bool RewriteTile(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (ins.OpCode != OpCodes.Call || call.HasGenericParameters ||
            ins.Previous?.OpCode.OpCodeType == OpCodeType.Prefix) return false;
        if (owner.FullName == "Terraria.WorldGen" && !call.HasThis) {
            if (call.Name == "KillTile_GetTileDustAmount") return BindTileHelper(ins, call, "DustAmount");
            return RewriteTileDefaults(body, ins, call, owner);
        }
        if (!call.HasThis || !owner.IsValueType) return false;
        if (owner.FullName == "Terraria.Tilemap")
            return call.Name == "get_Item" && BindTileHelper(ins, call, "At");
        if (owner.FullName != "Terraria.Tile") return false;

        string helper = call.Name switch {
            "get_TileType" or "get_type" => "ReadType",
            "set_TileType" or "set_type" => "WriteType",
            "get_WallType" or "get_wall" => "ReadWall",
            "set_WallType" or "set_wall" => "WriteWall",
            "get_TileFrameX" or "get_frameX" => "ReadFrameX",
            "set_TileFrameX" or "set_frameX" => "WriteFrameX",
            "get_TileFrameY" or "get_frameY" => "ReadFrameY",
            "set_TileFrameY" or "set_frameY" => "WriteFrameY",
            "get_LiquidAmount" or "get_liquid" => "ReadLiquid",
            "set_LiquidAmount" or "set_liquid" or "SetLiquid" => "WriteLiquid",
            "liquidType" when !call.HasParameters => "ReadLiquidType",
            _ => null
        };
        if (helper != null) return BindTileHelper(ins, call, helper);

        // The old methods still exist as internal tML members. Use their public equivalents.
        string name = call.Name switch {
            "active" => "HasTile", "inActive" => "IsActuated", "nactive" => "HasUnactuatedTile",
            "actuator" => "HasActuator", "halfBrick" => "IsHalfBlock",
            "color" => "TileColor", "wallColor" => "WallColor",
            "liquidType" => "LiquidType", "skipLiquid" => "SkipLiquid", "checkingLiquid" => "CheckingLiquid",
            "topSlope" => "TopSlope", "bottomSlope" => "BottomSlope",
            "leftSlope" => "LeftSlope", "rightSlope" => "RightSlope",
            "wire" => "RedWire", "wire2" => "BlueWire", "wire3" => "GreenWire", "wire4" => "YellowWire",
            "invisibleBlock" => "IsTileInvisible", "invisibleWall" => "IsWallInvisible",
            "fullbrightBlock" => "IsTileFullbright", "fullbrightWall" => "IsWallFullbright",
            "wallFrameX" => "WallFrameX", "wallFrameY" => "WallFrameY",
            _ => null
        };
        if (name == null) return false;
        var property = owner.Properties.FirstOrDefault(p => p.Name == name && !p.HasParameters);
        var accessor = call.HasParameters ? property?.SetMethod : property?.GetMethod;
        if (accessor == null || !accessor.IsPublic || accessor.IsStatic ||
            accessor.ReturnType.FullName != call.ReturnType.FullName || !accessor.Parameters
                .Select(p => p.ParameterType.FullName).SequenceEqual(call.Parameters.Select(p => p.ParameterType.FullName)))
            return false;
        ins.Operand = mod.ImportReference(accessor);
        return true;
    }

    private bool BindTileHelper(Instruction ins, MethodReference call, string helper)
    {
        var args = call.Parameters.Select(p => p.ParameterType.FullName);
        if (call.HasThis) args = args.Prepend(call.DeclaringType.FullName + "&");
        var target = libraries[1].GetType("BunnyLoader.Interop.DesktopTiles")?.Methods.FirstOrDefault(m =>
            m.IsPublic && m.IsStatic && m.Name == helper && m.ReturnType.FullName == call.ReturnType.FullName &&
            m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(args));
        if (target == null) return false;
        ins.Operand = mod.ImportReference(target);
        return true;
    }

    // Desktop WorldGen has fewer optional arguments. Only remove known defaults,
    // and disallow any alternate branch into the middle of their evaluation.
    private bool RewriteTileDefaults(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        int remove;
        int span;
        var end = ins.Previous;
        switch (call.Name) {
            case "SolidOrSlopedTile" when call.Parameters.Count is 2 or 3 &&
                    call.Parameters[^1].ParameterType.MetadataType == MetadataType.Boolean && end?.OpCode == OpCodes.Ldc_I4_0:
            case "SlopeTile" when call.Parameters.Count == 5 &&
                    call.Parameters[4].ParameterType.MetadataType == MetadataType.Boolean && end?.OpCode == OpCodes.Ldc_I4_1:
                remove = span = 1;
                break;
            case "GrowTree" when call.Parameters.Count == 4 && call.Parameters[2].ParameterType.MetadataType == MetadataType.Int32 &&
                    call.Parameters[3].ParameterType.MetadataType == MetadataType.Boolean &&
                    end?.OpCode == OpCodes.Ldc_I4_0 && end.Previous?.OpCode == OpCodes.Ldc_I4_0:
                remove = span = 2;
                break;
            case "OreRunner" when call.Parameters.Count == 9:
                // The desktop tile type is ushort, so require the caller's narrowing conversion too.
                var load = end?.Previous?.Previous;
                var init = load?.Previous;
                var address = init?.Previous;
                const string region = "System.Nullable`1<Microsoft.Xna.Framework.Rectangle>";
                if (call.Parameters[6].ParameterType.FullName != region || call.Parameters.Skip(4).Where((p, i) => i != 2)
                        .Any(p => p.ParameterType.MetadataType != MetadataType.Int32) ||
                    end?.OpCode != OpCodes.Ldc_I4_M1 || end.Previous?.OpCode != OpCodes.Ldc_I4_M1 ||
                    load?.OpCode.Code is not (Code.Ldloc or Code.Ldloc_S) || init?.OpCode != OpCodes.Initobj ||
                    init.Operand is not TypeReference type || type.FullName != region ||
                    address?.OpCode.Code is not (Code.Ldloca or Code.Ldloca_S) || address.Operand != load.Operand ||
                    address.Previous?.OpCode != OpCodes.Ldc_I4_M1 || address.Previous.Previous?.OpCode != OpCodes.Conv_U2)
                    return false;
                remove = 4;
                span = 7;
                break;
            default: return false;
        }
        var args = call.Parameters.Take(call.Parameters.Count - remove).Select(p => p.ParameterType.FullName).ToArray();
        if (call.Name == "OreRunner") args[^1] = "System.UInt16";
        var desktop = owner.Methods.FirstOrDefault(m => m.Name == call.Name && m.IsStatic && m.IsPublic &&
            m.ReturnType.FullName == call.ReturnType.FullName && m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(args));
        if (desktop == null) return false;
        var protectedRange = new HashSet<Instruction>();
        var cursor = ins;
        for (int i = 0; i < span; i++, cursor = cursor.Previous) protectedRange.Add(cursor);
        if (body.Instructions.Any(i => i.Operand is Instruction jump && protectedRange.Contains(jump) ||
            i.Operand is Instruction[] jumps && jumps.Any(protectedRange.Contains)) || body.ExceptionHandlers.Any(handler =>
            protectedRange.Contains(handler.TryStart) || protectedRange.Contains(handler.TryEnd) ||
            protectedRange.Contains(handler.HandlerStart) || protectedRange.Contains(handler.HandlerEnd) ||
            protectedRange.Contains(handler.FilterStart))) return false;

        var il = body.GetILProcessor();
        for (int i = 0; i < remove; i++) il.InsertBefore(ins, il.Create(OpCodes.Pop));
        ins.Operand = mod.ImportReference(desktop);
        return true;
    }
}
