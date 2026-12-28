// Data model adapted from Bunny Loader's TagCompound and TagConvert.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

namespace Terraria.ModLoader.IO
{
    public interface TagSerializable { TagCompound SerializeData(); }

    public class TagCompound : IEnumerable<KeyValuePair<string, object>>, ICloneable
    {
        private readonly Dictionary<string, object> values = new Dictionary<string, object>(StringComparer.Ordinal);

        public int Count { get { return values.Count; } }
        public object this[string key] { get { return Get<object>(key); } set { Set(key, value, true); } }

        public T Get<T>(string key)
        {
            object raw;
            values.TryGetValue(key, out raw);
            try { return (T)ConvertTag(typeof(T), raw); }
            catch (Exception error)
            {
                if (!ConversionError(error))
                    throw;
                throw new InvalidCastException("TagCompound: " + key + " cannot be read as " + typeof(T).Name, error);
            }
        }

        public bool TryGet<T>(string key, out T value)
        {
            if (values.ContainsKey(key))
            {
                try { value = Get<T>(key); return true; }
                catch (InvalidCastException) { }
            }
            value = default(T);
            return false;
        }

        public void Set(string key, object value, bool replace = false)
        {
            if (value == null)
                values.Remove(key);
            else if (replace)
                values[key] = Normalize(value, 0);
            else
                values.Add(key, Normalize(value, 0));
        }

        public void Add(string key, object value) { Set(key, value); }
        public void Add(KeyValuePair<string, object> item) { Set(item.Key, item.Value); }
        public bool ContainsKey(string key) { return values.ContainsKey(key); }
        public bool Remove(string key) { return values.Remove(key); }
        public void Clear() { values.Clear(); }

        public bool GetBool(string key) { return Get<bool>(key); }
        public byte GetByte(string key) { return Get<byte>(key); }
        public short GetShort(string key) { return Get<short>(key); }
        public int GetInt(string key) { return Get<int>(key); }
        public long GetLong(string key) { return Get<long>(key); }
        public float GetFloat(string key) { return Get<float>(key); }
        public double GetDouble(string key) { return Get<double>(key); }
        public string GetString(string key) { return Get<string>(key) ?? ""; }
        public byte[] GetByteArray(string key) { return Get<byte[]>(key); }
        public int[] GetIntArray(string key) { return Get<int[]>(key); }
        public TagCompound GetCompound(string key) { return Get<TagCompound>(key) ?? new TagCompound(); }
        public IList<T> GetList<T>(string key) { return Get<List<T>>(key); }

        public object Clone() { return Copy(this, 0); }
        public IEnumerator<KeyValuePair<string, object>> GetEnumerator() { return values.GetEnumerator(); }
        IEnumerator IEnumerable.GetEnumerator() { return GetEnumerator(); }

        private static object Normalize(object value, int depth)
        {
            if (depth > 128)
                throw new ArgumentException("TagCompound: список слишком глубокий.");
            if (value is bool) return (byte)((bool)value ? 1 : 0);
            if (value is byte || value is short || value is int || value is long || value is float ||
                value is double || value is string || value is byte[] || value is int[] || value is TagCompound)
                return value;
            if (value is sbyte) return unchecked((byte)(sbyte)value);
            if (value is ushort) return unchecked((short)(ushort)value);
            if (value is uint) return unchecked((int)(uint)value);
            if (value is ulong) return unchecked((long)(ulong)value);
            if (value is char) return unchecked((short)(char)value);
            if (value is Enum) return Convert.ToInt32(value, CultureInfo.InvariantCulture);
            var serializable = value as TagSerializable;
            if (serializable != null)
            {
                TagCompound tag = serializable.SerializeData();
                tag["<type>"] = value.GetType().FullName;
                return tag;
            }
            var list = value as IList;
            if (list != null)
            {
                var result = new List<object>(list.Count);
                foreach (object item in list)
                {
                    if (item == null)
                        throw new ArgumentException("TagCompound: список не может содержать null.");
                    result.Add(Normalize(item, depth + 1));
                }
                return result;
            }
            throw new ArgumentException("TagCompound: неподдерживаемый тип " + value.GetType().Name);
        }

        private static object Copy(object value, int depth)
        {
            if (depth > 128)
                throw new InvalidOperationException("TagCompound: слишком глубокие или циклические данные.");
            var compound = value as TagCompound;
            if (compound != null)
            {
                var result = new TagCompound();
                foreach (var item in compound)
                    result.values.Add(item.Key, Copy(item.Value, depth + 1));
                return result;
            }
            var list = value as List<object>;
            if (list != null)
                return list.ConvertAll(item => Copy(item, depth + 1));
            var array = value as Array;
            return array != null ? array.Clone() : value;
        }

        private static object ConvertTag(Type type, object value)
        {
            Type target = Nullable.GetUnderlyingType(type) ?? type;
            Type listElement = null;
            if (target.IsGenericType)
            {
                Type definition = target.GetGenericTypeDefinition();
                if (definition == typeof(List<>) || definition == typeof(IList<>) || definition == typeof(ICollection<>) ||
                    definition == typeof(IEnumerable<>) || definition == typeof(IReadOnlyList<>) || definition == typeof(IReadOnlyCollection<>))
                    listElement = target.GetGenericArguments()[0];
            }
            if (value == null)
            {
                if (target.IsArray) return Array.CreateInstance(target.GetElementType(), 0);
                if (listElement != null) return Activator.CreateInstance(typeof(List<>).MakeGenericType(listElement));
                return type.IsValueType ? Activator.CreateInstance(type) : null;
            }
            if (target.IsInstanceOfType(value)) return value;
            if (target == typeof(bool)) return Convert.ToDouble(value, CultureInfo.InvariantCulture) != 0;
            if (target.IsEnum) return Enum.ToObject(target, Convert.ToInt64(value, CultureInfo.InvariantCulture));
            if (target.IsPrimitive || target == typeof(decimal) || target == typeof(string))
                return Convert.ChangeType(value, target, CultureInfo.InvariantCulture);
            var tag = value as TagCompound;
            if (tag != null && typeof(TagSerializable).IsAssignableFrom(target))
            {
                string name = tag.GetString("<type>");
                Type subtype = name.Length == 0 ? null : target.Assembly.GetType(name);
                if (subtype != null && target.IsAssignableFrom(subtype))
                    target = subtype;
                FieldInfo field = target.GetField("DESERIALIZER", BindingFlags.Public | BindingFlags.Static);
                var deserialize = field == null ? null : field.GetValue(null) as Delegate;
                if (deserialize == null) throw new InvalidCastException("Missing DESERIALIZER: " + target.Name);
                return deserialize.DynamicInvoke(tag);
            }
            var input = value as IList;
            if (input != null && target.IsArray)
            {
                Type element = target.GetElementType();
                Array result = Array.CreateInstance(element, input.Count);
                for (int i = 0; i < input.Count; i++) result.SetValue(ConvertTag(element, input[i]), i);
                return result;
            }
            if (input != null && listElement != null)
            {
                var result = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(listElement));
                foreach (object item in input) result.Add(ConvertTag(listElement, item));
                return result;
            }
            throw new InvalidCastException();
        }

        private static bool ConversionError(Exception error)
        {
            return error is InvalidCastException || error is FormatException || error is OverflowException;
        }
    }
}
