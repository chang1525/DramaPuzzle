using System;
using System.Globalization;
using System.Text;

namespace DramaPuzzle.Core.Json
{
    public static class JsonWriter
    {
        public static string Write(JsonNode node, bool pretty = true)
        {
            var sb = new StringBuilder();
            WriteNode(sb, node, pretty, 0);
            return sb.ToString();
        }

        static void WriteNode(StringBuilder sb, JsonNode n, bool pretty, int depth)
        {
            switch (n?.Kind ?? JsonKind.Null)
            {
                case JsonKind.Null: sb.Append("null"); break;
                case JsonKind.Bool: sb.Append(n.AsBool ? "true" : "false"); break;
                case JsonKind.Number: sb.Append(FormatNumber(n.AsNumber)); break;
                case JsonKind.String: WriteString(sb, n.AsString); break;
                case JsonKind.Array:
                    if (n.Items.Count == 0) { sb.Append("[]"); break; }
                    sb.Append('[');
                    for (int k = 0; k < n.Items.Count; k++)
                    {
                        if (k > 0) sb.Append(',');
                        NewLine(sb, pretty, depth + 1);
                        WriteNode(sb, n.Items[k], pretty, depth + 1);
                    }
                    NewLine(sb, pretty, depth);
                    sb.Append(']');
                    break;
                case JsonKind.Object:
                    if (n.Members.Count == 0) { sb.Append("{}"); break; }
                    sb.Append('{');
                    for (int k = 0; k < n.Members.Count; k++)
                    {
                        if (k > 0) sb.Append(',');
                        NewLine(sb, pretty, depth + 1);
                        WriteString(sb, n.Members[k].Key);
                        sb.Append(pretty ? ": " : ":");
                        WriteNode(sb, n.Members[k].Value, pretty, depth + 1);
                    }
                    NewLine(sb, pretty, depth);
                    sb.Append('}');
                    break;
            }
        }

        static string FormatNumber(double v)
        {
            if (v == Math.Floor(v) && Math.Abs(v) < 1e15)
                return ((long)v).ToString(CultureInfo.InvariantCulture);
            return v.ToString("R", CultureInfo.InvariantCulture);
        }

        static void NewLine(StringBuilder sb, bool pretty, int depth)
        {
            if (!pretty) return;
            sb.Append('\n').Append(' ', depth * 2);
        }

        static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
