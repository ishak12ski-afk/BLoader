using System;
using System.ComponentModel;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader.IO;

namespace Terraria.ModLoader.Config;

[TypeConverter(typeof(ToFromStringConverter<WallDefinition>))]
public class WallDefinition : EntityDefinition
{
    public static readonly Func<TagCompound, WallDefinition> DESERIALIZER = Load;

    public WallDefinition() { }
    public WallDefinition(int type) : base(WallLoader.GetWall(type)?.FullName ?? WallID.Search.GetName(type)) { }
    public WallDefinition(string key) : base(key) { }
    public WallDefinition(string mod, string name) : base(mod, name) { }

    public static WallDefinition FromString(string s) => new(s);
    public static WallDefinition Load(TagCompound tag) => new(tag.GetString("mod"), tag.GetString("name"));

    public override int Type => Mod == "Terraria"
        ? WallID.Search.TryGetId(Name, out int id) ? id : -1
        : ModContent.TryFind(Mod, Name, out ModWall wall) ? wall.Type : -1;

    public override string DisplayName => IsUnloaded ? Language.GetTextValue("Mods.ModLoader.Unloaded") : Name;
}
