using System;
using System.Globalization;

namespace Terraria.ModLoader
{
    public sealed class ModLogger
    {
        private readonly string name;
        private Action<string> write;

        internal ModLogger(string name, Action<string> write)
        {
            this.name = name;
            this.write = write;
        }

        internal void SetSink(Action<string> sink) { write = sink; }
        public void Debug(object message) { Write("DEBUG", message); }
        public void Info(object message) { Write("INFO", message); }
        public void Warn(object message) { Write("WARN", message); }
        public void Error(object message) { Write("ERROR", message); }
        public void WarnFormat(string format, params object[] args)
        {
            Warn(string.Format(CultureInfo.CurrentCulture, format, args));
        }

        private void Write(string level, object message)
        {
            write("[" + level + "] " + name + ": " + Convert.ToString(message, CultureInfo.CurrentCulture));
        }
    }
}
