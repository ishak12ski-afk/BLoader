using System;
using System.Collections.Generic;

namespace Terraria.ModLoader
{
    public static class ModContent
    {
        [ThreadStatic]
        internal static Dictionary<Type, object> Current;

        public static T GetInstance<T>() where T : class
        {
            object instance;
            if (Current != null && Current.TryGetValue(typeof(T), out instance))
                return (T)instance;
            if (ModLoader.Current != null)
                foreach (Mod mod in ModLoader.Current)
                    if (mod.Instances != null && mod.Instances.TryGetValue(typeof(T), out instance))
                        return (T)instance;
            throw new InvalidOperationException("Тип ещё не загружен: " + typeof(T).FullName);
        }
    }
}
