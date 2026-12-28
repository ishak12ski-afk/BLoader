using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed partial class Converter
{
    private bool RewriteEntity(MethodBody body, Instruction ins, MethodReference call, TypeDefinition owner)
    {
        if (call.HasGenericParameters || call is GenericInstanceMethod ||
            ins.Previous?.OpCode.OpCodeType == OpCodeType.Prefix) return false;
        if (ins.OpCode == OpCodes.Ldftn) {
            // After removing the mobile Main box the delegate target is already the
            // desktop instance. These methods have the same signature on both sides.
            if (owner.FullName == "Terraria.Main" && call.HasThis && call.Name is "LoadItem" or "LoadProjectile") {
                var load = owner.Methods.FirstOrDefault(m => m.IsPublic && !m.IsStatic && Matches(m, call));
                if (load == null) return false;
                ins.Operand = mod.ImportReference(load);
                return true;
            }
            if (call.HasThis || owner.IsValueType || owner.HasGenericParameters || !wrappers.Contains(owner.FullName) ||
                call.Parameters.Count != 1 || call.Parameters[0].ParameterType.FullName != "BunnyLoader.Interop.GameObject" ||
                !(call.Name == "Is" && call.ReturnType.MetadataType == MetadataType.Boolean ||
                  call.Name == "From" && call.ReturnType.FullName == owner.FullName)) return false;
            var helper = libraries[1].GetType("BunnyLoader.Interop.DesktopEntities").Methods
                .Single(m => m.Name == call.Name && m.HasGenericParameters);
            var target = new GenericInstanceMethod(mod.ImportReference(helper));
            target.GenericArguments.Add(mod.ImportReference(owner));
            ins.Operand = target;
            return true;
        }
        if (ins.OpCode != OpCodes.Call || owner.Namespace != "Terraria" ||
            owner.Name is not ("Item" or "Main" or "Player" or "Projectile" or "NPC" or "Chest" or "PopupText")) return false;
        if (call.HasThis && !wrappers.Contains(owner.FullName)) return false;
        if (owner.Name == "Main" && call.Name is "get_dayRate" or "get_rainTime")
            return RewriteWorldTiming(body, ins, call);

        // WorldItem.inner is the same desktop Item, including the managed address.
        if (owner.Name == "Item" && call.Name == "get_inner" && call.HasThis && !call.HasParameters &&
            call.ReturnType.FullName == "Terraria.Item&" && CanReadCopy(ins, owner)) {
            ins.OpCode = OpCodes.Nop;
            ins.Operand = null;
            return true;
        }

        if (owner.Name == "Player" && call.HasThis && !call.HasParameters &&
            call.ReturnType.FullName == "System.Boolean&" && call.Name.StartsWith("get_")) {
            var parts = call.Name[4..].Split('_');
            if (parts.Length == 2) {
                var flag = parts[0] switch {
                    "hasJumpOption" => "Enabled", "canJumpAgain" => "Available",
                    "isPerformingJump" => "Active", _ => null
                };
                var jump = parts[1] switch {
                    "Cloud" => "CloudInABottle", "Blizzard" => "BlizzardInABottle",
                    "Sandstorm" => "SandstormInABottle", "Fart" => "FartInAJar",
                    "Sail" => "TsunamiInABottle", "WallOfFleshGoat" => "GoatMount",
                    "Basilisk" or "Santank" or "Unicorn" => parts[1] + "Mount", _ => null
                };
                if (flag != null && jump != null) {
                    var getter = libraries[0].GetType("Terraria.ModLoader.ExtraJump").Methods.Single(m => m.Name == "get_" + jump);
                    var access = libraries[1].GetType("Terraria.BunnyMovement").Methods.Single(m => m.Name == "BunnyJump" + flag);
                    return EmitGraphics(body, ins, new[] {
                        Instruction.Create(OpCodes.Ldind_Ref),
                        Instruction.Create(OpCodes.Call, mod.ImportReference(getter)),
                        Instruction.Create(OpCodes.Call, mod.ImportReference(access))
                    });
                }
            }
        }

        var suffix = call.Name switch {
            "get_ActiveItems" or "get_ActivePlayers" or "get_ActiveNPCs" or "get_ActiveProjectiles" or
                "get_ActivePlayerResourcesSet" => call.Name[4..],
            "set_BossBar" => "SetBossBar",
            "CalculateDamagePlayersTake" or "DoUpdate_WhilePaused" or "RefreshDoubleJumps" or
                "CancelAllJumpVisualEffects" or "GetDefaultDrawData" => call.Name,
            "New" or "SetDefaults" or "TurnToAir" or "CanBeChasedBy" or "AddBuff" or "QuickSpawnItem" or
                "SetTalkNPC" or "CloseSign" or "FindItem" or "RotatedRelativePoint" or "NewText" or
                "EntitySpriteDraw" or "PrepareDrawnEntityDrawing" or "ExplodeTiles" or "Assign" or "SetupShop" or
                "NewItem" or "ApplyDamageToNPC" or "StrikeNPC" or "FillWhipControlPoints" or "DefaultToMusicBox" => call.Name,
            _ => null
        };
        if (suffix == null) return false;
        string name = owner.Name + suffix;
        var args = call.Parameters.Select(p => p.ParameterType.FullName).ToList();
        if (call.HasThis) args.Insert(0, owner.FullName + "&");
        var bridge = libraries[1].GetType("BunnyLoader.Interop.DesktopEntities").Methods.FirstOrDefault(m =>
            m.IsStatic && m.IsPublic && m.Name == name && m.ReturnType.FullName == call.ReturnType.FullName &&
            m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(args));
        if (bridge == null) return false;
        if (!ValidateInventoryCall(body, ins, call, name)) return false;

        // These mobile 1.4.5 options have no equivalent in this desktop backend.
        // Only accept a literal default immediately before a single-entry call.
        if (name is "PlayerCancelAllJumpVisualEffects" or "PlayerRotatedRelativePoint" or "PlayerCloseSign" or "MainNewText" or "ProjectileExplodeTiles") {
            if (ins.Previous?.OpCode != OpCodes.Ldc_I4_0 || body.Instructions.Any(i => i.Operand == ins ||
                i.Operand is Instruction[] jumps && jumps.Contains(ins)) || body.ExceptionHandlers.Any(h =>
                h.TryStart == ins || h.HandlerStart == ins || h.FilterStart == ins)) return false;
        }
        ins.Operand = mod.ImportReference(bridge);
        return true;
    }
}
