using System;
using System.Linq;
using System.Reflection;

namespace Terraria.ModLoader.Config
{
    public enum ConfigScope { ServerSide, ClientSide }

    public abstract class ModConfig
    {
        public Mod Mod { get; internal set; }
        public string Name { get; internal set; }
        public string FullName { get { return Mod.Name + "/" + Name; } }
        public virtual string LocalizationCategory { get { return "Configs"; } }
        public abstract ConfigScope Mode { get; }
        public virtual bool Autoload(ref string name) { return Mod.ContentAutoloadingEnabled; }
        public virtual void OnLoaded() { }
        public virtual void OnChanged() { }
        public virtual ModConfig Clone() { return (ModConfig)MemberwiseClone(); }

        public virtual bool NeedsReload(ModConfig pendingConfig)
        {
            if (pendingConfig == null || pendingConfig.GetType() != GetType())
                throw new ArgumentException("Ожидается конфигурация того же типа.", "pendingConfig");
            return ConfigValues.Options(this).Any(member => member.IsDefined(typeof(ReloadRequiredAttribute), true) &&
                !Equals(ConfigValues.Get(member, this), ConfigValues.Get(member, pendingConfig)));
        }
    }

    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
    public sealed class ReloadRequiredAttribute : Attribute { }
}
