using System;
using System.Collections.Generic;
using System.IO;

namespace Terraria.ModLoader
{
    public abstract class Mod
    {
        protected Mod()
        {
            Settings = new GameSettings();
            ContentAutoloadingEnabled = true;
        }

        protected internal GameSettings Settings { get; private set; }

        public string Uid { get; internal set; }
        public string Name { get; internal set; }
        public string DisplayName { get; internal set; }
        public Version Version { get; internal set; }
        public ModLogger Logger { get; internal set; }
        public System.Reflection.Assembly Code { get { return GetType().Assembly; } }
        public bool ContentAutoloadingEnabled { get; protected set; }
        internal PackageFiles Files { get; set; }
        internal Dictionary<Type, object> Instances { get; set; }

        public bool FileExists(string name) { return Files.Exists(name); }
        public byte[] GetFileBytes(string name) { return Files.Read(name); }
        public Stream GetFileStream(string name, bool newFileStream = false)
        {
            return new MemoryStream(GetFileBytes(name), false);
        }
        public List<string> GetFileNames() { return Files.Names(); }

        public virtual void Load()
        {
        }

        public virtual void Unload() { }
        public virtual object Call(params object[] args) { return null; }
    }
}
