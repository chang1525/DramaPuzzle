using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DramaPuzzle.Core.Json
{
    public sealed class JsonFormatException : Exception
    {
        public int Line { get; }
        public int Column { get; }
        public JsonFormatException(string message, int line, int column)
            : base($"{message} (dòng {line}, cột {column})") { Line = line; Column = column; }
    }

    public static class JsonReader
    {
        public static JsonNode Parse(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            var p = new Parser(text);
            p.SkipWs();
            var node = p.Value();
            p.SkipWs();
            if (!p.End) throw p.Error("Thừa ký tự sau giá trị JSON");
            return node;
        }

        sealed class Parser
        {
            readonly string s;
            int i;

            public Parser(string text)
            {
                s = text;
                if (s.Length > 0 && s[0] == '﻿') i = 1;
            }

            public bool End => i >= s.Length;

            public JsonFormatException Error(string msg)
            {
                int line = 1, col = 1;
                for (int k = 0; k < i && k < s.Length; k++)
                {
                    if (s[k] == '\n') { line++; col = 1; }
                    else col++;
                }
                return new JsonFormatException(msg, line, col);
            }

            public void SkipWs()
            {
                while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++;
            }

            public JsonNode Value()
            {
                if (End) throw Error("Thiếu giá trị");
                char c = s[i];
                switch (c)
                {
                    case '{': return Obj();
                    case '[': return Arr();
                    case '"': return JsonNode.Str(Str());
                    case 't': Lit("true"); return JsonNode.Bool(true);
                    case 'f': Lit("false"); return JsonNode.Bool(false);
                    case 'n': Lit("null"); return JsonNode.Null();
                }
                if (c == '-' || (c >= '0' && c <= '9')) return Num();
                throw Error($"Ký tự không hợp lệ '{c}'");
            }

            void Lit(string word)
            {
                if (i + word.Length > s.Length || string.CompareOrdinal(s, i, word, 0, word.Length) != 0)
                    throw Error($"Mong đợi '{word}'");
                i += word.Length;
            }

            JsonNode Num()
            {
                int start = i;
                if (s[i] == '-') i++;
                while (i < s.Length && "0123456789.eE+-".IndexOf(s[i]) >= 0) i++;
                var token = s.Substring(start, i - start);
                if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
                    throw Error($"Số không hợp lệ '{token}'");
                return JsonNode.Num(v);
            }

            string Str()
            {
                i++; // mở ngoặc kép
                var sb = new StringBuilder();
                while (true)
                {
                    if (End) throw Error("Chuỗi chưa đóng");
                    char c = s[i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (End) throw Error("Escape chưa hoàn tất");
                    char e = s[i++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (i + 4 > s.Length) throw Error("\\u thiếu ký tự");
                            sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            i += 4;
                            break;
                        default: throw Error($"Escape không hợp lệ '\\{e}'");
                    }
                }
            }

            JsonNode Arr()
            {
                i++;
                var items = new List<JsonNode>();
                SkipWs();
                if (!End && s[i] == ']') { i++; return JsonNode.Arr(items); }
                while (true)
                {
                    SkipWs();
                    items.Add(Value());
                    SkipWs();
                    if (End) throw Error("Mảng chưa đóng");
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == ']') { i++; return JsonNode.Arr(items); }
                    throw Error("Mong đợi ',' hoặc ']'");
                }
            }

            JsonNode Obj()
            {
                i++;
                var members = new List<KeyValuePair<string, JsonNode>>();
                SkipWs();
                if (!End && s[i] == '}') { i++; return JsonNode.Obj(members); }
                while (true)
                {
                    SkipWs();
                    if (End || s[i] != '"') throw Error("Mong đợi tên khoá");
                    var key = Str();
                    SkipWs();
                    if (End || s[i] != ':') throw Error("Mong đợi ':'");
                    i++;
                    SkipWs();
                    members.Add(new KeyValuePair<string, JsonNode>(key, Value()));
                    SkipWs();
                    if (End) throw Error("Object chưa đóng");
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == '}') { i++; return JsonNode.Obj(members); }
                    throw Error("Mong đợi ',' hoặc '}'");
                }
            }
        }
    }
}
