using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;

namespace Terraria.ModLoader.Config
{
    internal static class ConfigValues
    {
        internal static IEnumerable<MemberInfo> Options(ModConfig config)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
            Type type = config.GetType();
            return type.GetFields(flags).Where(field => !field.IsInitOnly).Cast<MemberInfo>()
                .Concat(type.GetProperties(flags).Where(property => property.GetIndexParameters().Length == 0 &&
                    property.GetGetMethod() != null && property.GetSetMethod() != null))
                .Where(member => !member.IsDefined(typeof(ScriptIgnoreAttribute), true) &&
                    !member.GetCustomAttributesData().Any(attribute =>
                        attribute.AttributeType.FullName == "Newtonsoft.Json.JsonIgnoreAttribute"));
        }

        internal static object Get(MemberInfo member, ModConfig config)
        {
            var field = member as FieldInfo;
            return field != null ? field.GetValue(config) : ((PropertyInfo)member).GetValue(config, null);
        }

        internal static void Load(ModConfig config, string file)
        {
            var serializer = new JavaScriptSerializer();
            var saved = new Dictionary<string, object>();
            if (File.Exists(file))
            {
                using (var stream = File.OpenRead(file))
                {
                    if (stream.Length > 2 * 1024 * 1024)
                        throw new InvalidDataException("Файл конфигурации слишком большой.");
                    using (var reader = new StreamReader(stream))
                        saved = serializer.Deserialize<Dictionary<string, object>>(reader.ReadToEnd());
                }
                if (saved == null)
                    throw new InvalidDataException("Конфигурация должна быть объектом JSON.");
            }

            foreach (MemberInfo member in Options(config))
            {
                var field = member as FieldInfo;
                Type type = field != null ? field.FieldType : ((PropertyInfo)member).PropertyType;
                object value;
                if (saved.TryGetValue(member.Name, out value))
                    value = serializer.Deserialize(serializer.Serialize(value), type);
                else
                {
                    var fallback = (DefaultValueAttribute)Attribute.GetCustomAttribute(member, typeof(DefaultValueAttribute));
                    if (fallback == null)
                        continue;
                    value = fallback.Value;
                }
                if (field != null)
                    field.SetValue(config, value);
                else
                    ((PropertyInfo)member).SetValue(config, value, null);
            }
        }
    }
}
