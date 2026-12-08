using System;
using System.Collections.Generic;

namespace DramaPuzzle.Core.Json
{
    public enum JsonKind { Null, Bool, Number, String, Array, Object }

    /// <summary>Cây JSON giữ nguyên thứ tự key; Get trả null khi thiếu key.</summary>
    public sealed class JsonNode
    {
        static readonly IReadOnlyList<JsonNode> NoItems = Array.Empty<JsonNode>();
        static readonly IReadOnlyList<KeyValuePair<string, JsonNode>> NoMembers = Array.Empty<KeyValuePair<string, JsonNode>>();

        public JsonKind Kind { get; }
        public bool AsBool { get; }
        public double AsNumber { get; }
        public string AsString { get; }
        public IReadOnlyList<JsonNode> Items { get; }
        public IReadOnlyList<KeyValuePair<string, JsonNode>> Members { get; }

        JsonNode(JsonKind kind, bool b = false, double n = 0, string s = null,
            IReadOnlyList<JsonNode> items = null, IReadOnlyList<KeyValuePair<string, JsonNode>> members = null)
        {
            Kind = kind; AsBool = b; AsNumber = n; AsString = s;
            Items = items ?? NoItems; Members = members ?? NoMembers;
        }

        public static JsonNode Null() => new JsonNode(JsonKind.Null);
        public static JsonNode Bool(bool v) => new JsonNode(JsonKind.Bool, b: v);
        public static JsonNode Num(double v) => new JsonNode(JsonKind.Number, n: v);
        public static JsonNode Str(string v) => v == null ? Null() : new JsonNode(JsonKind.String, s: v);
        public static JsonNode Arr(IEnumerable<JsonNode> items) => new JsonNode(JsonKind.Array, items: new List<JsonNode>(items));
        public static JsonNode Obj(IEnumerable<KeyValuePair<string, JsonNode>> members) => new JsonNode(JsonKind.Object, members: new List<KeyValuePair<string, JsonNode>>(members));

        public JsonNode Get(string key)
        {
            if (Kind != JsonKind.Object) return null;
            for (int i = 0; i < Members.Count; i++)
                if (Members[i].Key == key) return Members[i].Value;
            return null;
        }

        public bool Has(string key) => Get(key) != null;
    }
}
