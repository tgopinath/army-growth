using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ArmyGrowth
{
    /// <summary>
    /// Small JSON reader/writer for the Realtime Database REST API. JsonUtility can't read objects keyed
    /// by player id, so this parses into Dictionary&lt;string, object&gt; / List&lt;object&gt; / string /
    /// double / bool / null. Writes the same shapes back (numbers that are whole are written without a dot).
    /// </summary>
    public static class Json
    {
        public static object Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            int i = 0;
            var v = Value(text, ref i);
            Skip(text, ref i);
            if (i != text.Length) throw new FormatException("Trailing characters in JSON at " + i);
            return v;
        }

        public static bool TryParse(string text, out object value)
        {
            try { value = Parse(text); return true; }
            catch (Exception) { value = null; return false; }
        }

        static void Skip(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++;
        }

        static object Value(string s, ref int i)
        {
            Skip(s, ref i);
            if (i >= s.Length) throw new FormatException("Unexpected end of JSON");
            char c = s[i];
            switch (c)
            {
                case '{':
                {
                    i++;
                    var d = new Dictionary<string, object>();
                    Skip(s, ref i);
                    if (i < s.Length && s[i] == '}') { i++; return d; }
                    while (true)
                    {
                        Skip(s, ref i);
                        string k = Str(s, ref i);
                        Skip(s, ref i);
                        Expect(s, ref i, ':');
                        d[k] = Value(s, ref i);
                        Skip(s, ref i);
                        if (i < s.Length && s[i] == ',') { i++; continue; }
                        Expect(s, ref i, '}');
                        return d;
                    }
                }
                case '[':
                {
                    i++;
                    var l = new List<object>();
                    Skip(s, ref i);
                    if (i < s.Length && s[i] == ']') { i++; return l; }
                    while (true)
                    {
                        l.Add(Value(s, ref i));
                        Skip(s, ref i);
                        if (i < s.Length && s[i] == ',') { i++; continue; }
                        Expect(s, ref i, ']');
                        return l;
                    }
                }
                case '"': return Str(s, ref i);
                case 't': Word(s, ref i, "true"); return true;
                case 'f': Word(s, ref i, "false"); return false;
                case 'n': Word(s, ref i, "null"); return null;
                default:
                {
                    int start = i;
                    while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
                    if (start == i) throw new FormatException("Unexpected character '" + c + "' at " + i);
                    return double.Parse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
                }
            }
        }

        static void Expect(string s, ref int i, char c)
        {
            if (i >= s.Length || s[i] != c) throw new FormatException("Expected '" + c + "' at " + i);
            i++;
        }

        static void Word(string s, ref int i, string w)
        {
            if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) throw new FormatException("Expected " + w + " at " + i);
            i += w.Length;
        }

        static string Str(string s, ref int i)
        {
            Expect(s, ref i, '"');
            var sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) break;
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (i + 4 > s.Length) throw new FormatException("Bad \\u escape");
                        sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: sb.Append(e); break;
                }
            }
            throw new FormatException("Unterminated string");
        }

        // ------------------------------------------------------------------ writing

        public static string Write(object v)
        {
            var sb = new StringBuilder();
            WriteTo(sb, v);
            return sb.ToString();
        }

        static void WriteTo(StringBuilder sb, object v)
        {
            switch (v)
            {
                case null: sb.Append("null"); return;
                case string s: Quote(sb, s); return;
                case bool b: sb.Append(b ? "true" : "false"); return;
                case int n: sb.Append(n.ToString(CultureInfo.InvariantCulture)); return;
                case long n: sb.Append(n.ToString(CultureInfo.InvariantCulture)); return;
                case float f: Number(sb, f); return;
                case double d: Number(sb, d); return;
                case IDictionary<string, object> d:
                {
                    sb.Append('{');
                    bool first = true;
                    foreach (var kv in d)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        Quote(sb, kv.Key);
                        sb.Append(':');
                        WriteTo(sb, kv.Value);
                    }
                    sb.Append('}');
                    return;
                }
                case System.Collections.IEnumerable e:
                {
                    sb.Append('[');
                    bool first = true;
                    foreach (var x in e)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        WriteTo(sb, x);
                    }
                    sb.Append(']');
                    return;
                }
                default: Quote(sb, Convert.ToString(v, CultureInfo.InvariantCulture)); return;
            }
        }

        static void Number(StringBuilder sb, double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) { sb.Append("0"); return; }
            if (Math.Abs(d - Math.Round(d)) < 1e-9 && Math.Abs(d) < 9e15) sb.Append(((long)Math.Round(d)).ToString(CultureInfo.InvariantCulture));
            else sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
        }

        static void Quote(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        // ------------------------------------------------------------------ reading helpers

        public static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;

        public static object Get(object v, string key) =>
            v is Dictionary<string, object> d && d.TryGetValue(key, out var x) ? x : null;

        public static string Str(object v, string key, string fallback = "") => Get(v, key) is string s ? s : fallback;

        public static long Long(object v, string key, long fallback = 0)
        {
            var x = Get(v, key);
            if (x is double d) return (long)Math.Round(d);
            if (x is string s && long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l)) return l;
            return fallback;
        }

        public static int Int(object v, string key, int fallback = 0) => (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, Long(v, key, fallback)));

        public static bool Bool(object v, string key) => Get(v, key) is bool b && b;
    }
}
