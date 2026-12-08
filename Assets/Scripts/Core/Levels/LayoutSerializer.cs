using System.Collections.Generic;
using System.Linq;
using DramaPuzzle.Core.Json;

namespace DramaPuzzle.Core.Levels
{
    public static class LayoutSerializer
    {
        public static string ToJson(LevelLayout l)
        {
            var positions = l.Positions.OrderBy(kv => kv.Key).Select(kv => new KeyValuePair<string, JsonNode>(kv.Key,
                JsonNode.Obj(new[] { Member("x", JsonNode.Num(kv.Value.X)), Member("y", JsonNode.Num(kv.Value.Y)) })));
            var scales = l.ActorScale.OrderBy(kv => kv.Key).Select(kv => Member(kv.Key, JsonNode.Num(kv.Value)));
            var root = JsonNode.Obj(new[]
            {
                Member("formatVersion", JsonNode.Num(l.FormatVersion)),
                Member("levelId", JsonNode.Str(l.LevelId)),
                Member("characterScale", JsonNode.Num(l.CharacterScale)),
                Member("positions", JsonNode.Obj(positions)),
                Member("actorScale", JsonNode.Obj(scales)),
                Member("endingFile", JsonNode.Str(l.EndingFile)),
            });
            return JsonWriter.Write(root);
        }

        public static LevelLayout FromJson(string json)
        {
            var root = JsonReader.Parse(json);
            var l = new LevelLayout
            {
                FormatVersion = (int)(Num(root.Get("formatVersion")) ?? 1),
                LevelId = Str(root.Get("levelId")),
                CharacterScale = (float)(Num(root.Get("characterScale")) ?? 1),
                EndingFile = Str(root.Get("endingFile")),
            };
            var pos = root.Get("positions");
            if (pos != null)
                foreach (var kv in pos.Members)
                {
                    var x = Num(kv.Value.Get("x")); var y = Num(kv.Value.Get("y"));
                    if (x.HasValue && y.HasValue) l.Positions[kv.Key] = new BoardPoint((float)x.Value, (float)y.Value);
                }
            var sc = root.Get("actorScale");
            if (sc != null)
                foreach (var kv in sc.Members)
                {
                    var v = Num(kv.Value);
                    if (v.HasValue) l.ActorScale[kv.Key] = (float)v.Value;
                }
            return l;
        }

        static KeyValuePair<string, JsonNode> Member(string k, JsonNode v) => new KeyValuePair<string, JsonNode>(k, v);
        static double? Num(JsonNode n) => n != null && n.Kind == JsonKind.Number ? n.AsNumber : (double?)null;
        static string Str(JsonNode n) => n != null && n.Kind == JsonKind.String && n.AsString.Length > 0 ? n.AsString : null;
    }
}
