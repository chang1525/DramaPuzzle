using System;
using System.Collections.Generic;
using System.Linq;
using DramaPuzzle.Core.Json;

namespace DramaPuzzle.Core.Session
{
    /// <summary>Lượt chơi dở cần bảo toàn khi tắt game (GDD §7.1).</summary>
    public sealed class SessionSnapshot
    {
        public int FormatVersion = 1;
        public string LevelId;
        public string LevelVersion;
        public int Lives;
        public SessionState State;
        public List<string> Placed = new List<string>();
        public List<string> FiredReactions = new List<string>();
        public Dictionary<string, string> Names = new Dictionary<string, string>();
    }

    public static class SnapshotSerializer
    {
        public static string ToJson(SessionSnapshot s)
        {
            KeyValuePair<string, JsonNode> M(string k, JsonNode v) => new KeyValuePair<string, JsonNode>(k, v);
            return JsonWriter.Write(JsonNode.Obj(new[]
            {
                M("formatVersion", JsonNode.Num(s.FormatVersion)),
                M("levelId", JsonNode.Str(s.LevelId)),
                M("levelVersion", JsonNode.Str(s.LevelVersion)),
                M("lives", JsonNode.Num(s.Lives)),
                M("state", JsonNode.Str(s.State.ToString())),
                M("placed", JsonNode.Arr(s.Placed.Select(JsonNode.Str))),
                M("firedReactions", JsonNode.Arr(s.FiredReactions.Select(JsonNode.Str))),
                M("names", JsonNode.Obj(s.Names.OrderBy(k => k.Key, StringComparer.Ordinal).Select(kv => M(kv.Key, JsonNode.Str(kv.Value))))),
            }));
        }

        public static SessionSnapshot FromJson(string json)
        {
            var r = JsonReader.Parse(json);
            var s = new SessionSnapshot
            {
                FormatVersion = (int)(r.Get("formatVersion")?.AsNumber ?? 1),
                LevelId = r.Get("levelId")?.AsString,
                LevelVersion = r.Get("levelVersion")?.AsString,
                Lives = (int)(r.Get("lives")?.AsNumber ?? 2),
                State = Enum.TryParse(r.Get("state")?.AsString, out SessionState st) ? st : SessionState.Active,
            };
            foreach (var n in r.Get("placed")?.Items ?? Array.Empty<JsonNode>()) if (n.Kind == JsonKind.String) s.Placed.Add(n.AsString);
            foreach (var n in r.Get("firedReactions")?.Items ?? Array.Empty<JsonNode>()) if (n.Kind == JsonKind.String) s.FiredReactions.Add(n.AsString);
            foreach (var kv in r.Get("names")?.Members ?? Array.Empty<KeyValuePair<string, JsonNode>>()) if (kv.Value.Kind == JsonKind.String) s.Names[kv.Key] = kv.Value.AsString;
            return s;
        }
    }
}
