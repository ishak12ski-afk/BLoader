using System;
using System.Collections.Generic;
using System.Linq;

namespace Terraria.ModLoader
{
    public static class ModLoader
    {
        [ThreadStatic]
        internal static List<Mod> Current;

        public static Mod[] Mods { get { return Current == null ? new Mod[0] : Current.ToArray(); } }

        public static bool TryGetMod(string name, out Mod mod)
        {
            mod = null;
            if (Current == null || string.IsNullOrEmpty(name))
                return false;
            mod = Current.FirstOrDefault(candidate => string.Equals(candidate.Uid, name, StringComparison.OrdinalIgnoreCase));
            if (mod != null)
                return true;
            Mod[] matches = Current.Where(candidate => string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase))
                .Take(2).ToArray();
            if (matches.Length != 1)
                return false;
            mod = matches[0];
            return true;
        }

        public static Mod GetMod(string name)
        {
            Mod mod;
            if (TryGetMod(name, out mod))
                return mod;
            throw new KeyNotFoundException("Мод отсутствует или его имя неоднозначно: " + name);
        }
    }
}
