namespace Terraria.ModLoader
{
    public abstract class ModSystem
    {
        public Mod Mod { get; internal set; }
        public string Name { get { return GetType().Name; } }
        public virtual bool IsLoadingEnabled(Mod mod) { return true; }
        public virtual void Load() { }
        public virtual void Unload() { }
        public virtual void OnModLoad() { }
        public virtual void OnModUnload() { }
        public virtual void OnWorldLoad() { }
        public virtual void OnWorldUnload() { }
        public virtual void PostUpdateEverything() { }
    }
}
