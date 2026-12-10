using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BaseAnalytics.Core
{
    /// <summary>Small JSON writer (no dependencies, invariant culture, NaN/Infinity become null).</summary>
    public sealed class JsonWriter
    {
        readonly StringBuilder _sb = new StringBuilder(4096);
        // One entry per open container: true once it holds at least one item.
        readonly Stack<bool> _hasItems = new Stack<bool>();
        bool _afterName;

        public override string ToString() => _sb.ToString();

        void BeforeItem()
        {
            if (_afterName) { _afterName = false; return; }
            if (_hasItems.Count == 0) return;
            if (_hasItems.Peek()) _sb.Append(',');
            else { _hasItems.Pop(); _hasItems.Push(true); }
        }

        public JsonWriter BeginObject() { BeforeItem(); _sb.Append('{'); _hasItems.Push(false); return this; }
        public JsonWriter EndObject() { _hasItems.Pop(); _sb.Append('}'); return this; }
        public JsonWriter BeginArray() { BeforeItem(); _sb.Append('['); _hasItems.Push(false); return this; }
        public JsonWriter EndArray() { _hasItems.Pop(); _sb.Append(']'); return this; }

        public JsonWriter Name(string name)
        {
            BeforeItem();
            Str(name);
            _sb.Append(':');
            _afterName = true;
            return this;
        }

        public JsonWriter Value(string s) { BeforeItem(); if (s == null) _sb.Append("null"); else Str(s); return this; }
        public JsonWriter Value(bool b) { BeforeItem(); _sb.Append(b ? "true" : "false"); return this; }
        public JsonWriter Value(long n) { BeforeItem(); _sb.Append(n.ToString(CultureInfo.InvariantCulture)); return this; }
        public JsonWriter Value(double d, int decimals = 2)
        {
            BeforeItem();
            if (double.IsNaN(d) || double.IsInfinity(d)) _sb.Append("null");
            else _sb.Append(System.Math.Round(d, decimals).ToString("R", CultureInfo.InvariantCulture));
            return this;
        }

        public JsonWriter Prop(string name, string v) => Name(name).Value(v);
        public JsonWriter Prop(string name, bool v) => Name(name).Value(v);
        public JsonWriter Prop(string name, long v) => Name(name).Value(v);
        public JsonWriter Prop(string name, double v, int decimals = 2) => Name(name).Value(v, decimals);

        void Str(string s)
        {
            _sb.Append('"');
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': _sb.Append("\\\""); break;
                    case '\\': _sb.Append("\\\\"); break;
                    case '\n': _sb.Append("\\n"); break;
                    case '\r': _sb.Append("\\r"); break;
                    case '\t': _sb.Append("\\t"); break;
                    default:
                        // Escaping < and > keeps names safe if they ever end up in HTML.
                        if (c < 0x20 || c == '<' || c == '>') _sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else _sb.Append(c);
                        break;
                }
            }
            _sb.Append('"');
        }
    }
}
