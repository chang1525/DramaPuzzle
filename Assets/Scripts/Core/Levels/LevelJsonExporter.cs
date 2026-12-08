using System.Collections.Generic;
using System.Linq;
using DramaPuzzle.Core.Json;

namespace DramaPuzzle.Core.Levels
{
    /// <summary>Xuất level.json đã chỉnh: chỉ thay correctPosition/position theo layout, mọi trường khác giữ nguyên.</summary>
    public static class LevelJsonExporter
    {
        public static string WithLayoutPositions(string originalJson, LevelLayout layout)
        {
            var root = JsonReader.Parse(originalJson);
            var members = root.Members.Select(m => m.Key == "characters" && m.Value.Kind == JsonKind.Array
                ? new KeyValuePair<string, JsonNode>(m.Key, JsonNode.Arr(m.Value.Items.Select(c => ReplacePosition(c, layout))))
                : m).ToList();
            return JsonWriter.Write(JsonNode.Obj(members));
        }

        static JsonNode ReplacePosition(JsonNode character, LevelLayout layout)
        {
            var id = character.Get("id")?.AsString;
            if (id == null || layout == null || !layout.Positions.TryGetValue(id, out var p)) return character;
            return JsonNode.Obj(character.Members.Select(m =>
                (m.Key == "correctPosition" || m.Key == "position") && m.Value.Kind == JsonKind.Object
                    ? new KeyValuePair<string, JsonNode>(m.Key, JsonNode.Obj(new[]
                    {
                        new KeyValuePair<string, JsonNode>("x", JsonNode.Num(System.Math.Round(p.X, 3))),
                        new KeyValuePair<string, JsonNode>("y", JsonNode.Num(System.Math.Round(p.Y, 3))),
                    }))
                    : m));
        }
    }
}
