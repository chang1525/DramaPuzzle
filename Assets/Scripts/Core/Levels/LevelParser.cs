using System.Collections.Generic;
using DramaPuzzle.Core.Json;

namespace DramaPuzzle.Core.Levels
{
    /// <summary>
    /// Đọc level.json (schema drama-level-runtime-2.3, export Level Tool V1.45).
    /// Chỉ báo lỗi cấu trúc (FIELD_MISSING / FIELD_TYPE / JSON_SYNTAX); lỗi logic do LevelValidator.
    /// </summary>
    public static class LevelParser
    {
        public static ParseResult Parse(string json)
        {
            var result = new ParseResult();
            JsonNode root;
            try { root = JsonReader.Parse(json); }
            catch (JsonFormatException e)
            {
                result.Issues.Add(LevelIssue.Error("JSON_SYNTAX", "", e.Message));
                return result;
            }

            var ctx = new Ctx(result.Issues);
            if (root.Kind != JsonKind.Object)
            {
                ctx.Type("", "object");
                return result;
            }

            var level = new LevelDefinition();
            level.SchemaVersion = ctx.Str(root, "schemaVersion", "schemaVersion");

            var lv = ctx.Obj(root, "level", "level");
            if (lv != null)
            {
                level.Id = ctx.Str(lv, "id", "level.id");
                var num = lv.Get("number");
                level.Number = num != null && num.Kind == JsonKind.Number ? (int?)num.AsNumber : null;
                level.Version = ctx.Str(lv, "version", "level.version", required: false);
                level.DramaHook = ctx.Str(lv, "dramaHook", "level.dramaHook", required: false) ?? "";
            }

            var scene = ctx.Obj(root, "scene", "scene");
            var staticIds = new List<string>();
            if (scene != null)
            {
                level.BackgroundAssetId = ctx.Str(scene, "backgroundAssetId", "scene.backgroundAssetId");
                var statics = scene.Get("staticAssets");
                if (statics != null)
                {
                    if (statics.Kind != JsonKind.Array) ctx.Type("scene.staticAssets", "array");
                    else
                        for (int i = 0; i < statics.Items.Count; i++)
                        {
                            var id = ctx.Str(statics.Items[i], "assetId", $"scene.staticAssets[{i}].assetId");
                            if (id != null) staticIds.Add(id);
                        }
                }
            }
            level.StaticAssetIds = staticIds;

            level.Actors = ParseActors(ctx, root);
            level.Clues = ParseClues(ctx, root);

            var reveal = ctx.Obj(root, "dramaReveal", "dramaReveal");
            level.RevealText = reveal != null ? ctx.Str(reveal, "text", "dramaReveal.text", required: false) ?? "" : "";
            level.RevealWhenPlaced = reveal != null ? ctx.StrList(reveal, "revealWhenPlaced", "dramaReveal.revealWhenPlaced", required: false) : new List<string>();

            var ending = ctx.Obj(root, "ending", "ending");
            if (ending != null)
            {
                level.EndingImageAssetId = ctx.Str(ending, "imageAssetId", "ending.imageAssetId", required: false);
                level.EndingText = ctx.Str(ending, "endingText", "ending.endingText", required: false) ?? "";
                level.EndingCta = ctx.Str(ending, "cta", "ending.cta", required: false) ?? "";
            }

            result.Level = result.HasErrors ? null : level;
            return result;
        }

        static List<ActorDef> ParseActors(Ctx ctx, JsonNode root)
        {
            var list = new List<ActorDef>();
            var arr = ctx.Arr(root, "characters", "characters");
            if (arr == null) return list;
            for (int i = 0; i < arr.Items.Count; i++)
            {
                var c = arr.Items[i];
                var p = $"characters[{i}]";
                if (c.Kind != JsonKind.Object) { ctx.Type(p, "object"); continue; }

                var id = ctx.Str(c, "id", p + ".id");
                var typeText = ctx.Str(c, "type", p + ".type");
                ActorType type = ActorType.Fixed;
                if (typeText == "MOVABLE") type = ActorType.Movable;
                else if (typeText == "FIXED") type = ActorType.Fixed;
                else if (typeText != null) ctx.Issues.Add(LevelIssue.Error("FIELD_TYPE", p + ".type", $"type phải là MOVABLE hoặc FIXED, gặp '{typeText}'"));

                var poolText = ctx.Str(c, "namePool", p + ".namePool", required: false);
                var pool = poolText == "MALE" ? NamePool.Male : poolText == "FEMALE" ? NamePool.Female : NamePool.Neutral;

                var posKey = type == ActorType.Movable ? "correctPosition" : "position";
                var pos = ctx.Obj(c, posKey, $"{p}.{posKey}");
                var point = new BoardPoint(float.NaN, float.NaN);
                if (pos != null)
                {
                    var x = ctx.Num(pos, "x", $"{p}.{posKey}.x");
                    var y = ctx.Num(pos, "y", $"{p}.{posKey}.y");
                    point = new BoardPoint((float)(x ?? double.NaN), (float)(y ?? double.NaN));
                }

                string initial = null;
                var assets = ctx.Obj(c, "assets", p + ".assets");
                if (assets != null) initial = ctx.Str(assets, "initial", p + ".assets.initial");

                var reactions = new List<ReactionEvent>();
                var evs = c.Get("reactionEvents");
                if (evs != null)
                {
                    if (evs.Kind != JsonKind.Array) ctx.Type(p + ".reactionEvents", "array");
                    else
                        for (int e = 0; e < evs.Items.Count; e++)
                        {
                            var ev = evs.Items[e];
                            var ep = $"{p}.reactionEvents[{e}]";
                            if (ev.Kind != JsonKind.Object) { ctx.Type(ep, "object"); continue; }
                            var when = ctx.StrList(ev, "whenPlaced", ep + ".whenPlaced");
                            var steps = new List<ReactionStep>();
                            var sarr = ctx.Arr(ev, "steps", ep + ".steps");
                            if (sarr != null)
                                for (int s = 0; s < sarr.Items.Count; s++)
                                {
                                    var sp = $"{ep}.steps[{s}]";
                                    var asset = ctx.Str(sarr.Items[s], "assetId", sp + ".assetId");
                                    var dur = ctx.Num(sarr.Items[s], "duration", sp + ".duration");
                                    steps.Add(new ReactionStep(asset, (float)(dur ?? double.NaN)));
                                }
                            var end = ctx.Str(ev, "endAssetId", ep + ".endAssetId", required: false);
                            reactions.Add(new ReactionEvent(e, when, steps, end));
                        }
                }

                list.Add(new ActorDef(id, type, pool, point, initial, reactions));
            }
            return list;
        }

        static List<ClueDef> ParseClues(Ctx ctx, JsonNode root)
        {
            var list = new List<ClueDef>();
            var arr = ctx.Arr(root, "clues", "clues");
            if (arr == null) return list;
            for (int i = 0; i < arr.Items.Count; i++)
            {
                var c = arr.Items[i];
                var p = $"clues[{i}]";
                if (c.Kind != JsonKind.Object) { ctx.Type(p, "object"); continue; }
                var id = ctx.Str(c, "id", p + ".id");
                var parentNode = c.Get("parentId");
                string parent = null;
                if (parentNode != null && parentNode.Kind == JsonKind.String && parentNode.AsString.Length > 0) parent = parentNode.AsString;
                else if (parentNode != null && parentNode.Kind != JsonKind.Null && parentNode.Kind != JsonKind.String) ctx.Type(p + ".parentId", "string|null");
                var text = ctx.Str(c, "text", p + ".text", required: false) ?? "";
                var start = ctx.Str(c, "startState", p + ".startState", required: false);
                bool active = start != null ? start == "ACTIVE" : parent == null;
                var when = ctx.StrList(c, "completeWhenPlaced", p + ".completeWhenPlaced");
                list.Add(new ClueDef(id, parent, text, active, when));
            }
            return list;
        }

        sealed class Ctx
        {
            public readonly List<LevelIssue> Issues;
            public Ctx(List<LevelIssue> issues) { Issues = issues; }

            public void Missing(string path) => Issues.Add(LevelIssue.Error("FIELD_MISSING", path, $"Thiếu trường bắt buộc '{path}'"));
            public void Type(string path, string expected) => Issues.Add(LevelIssue.Error("FIELD_TYPE", path, $"'{path}' phải là {expected}"));

            JsonNode Field(JsonNode parent, string key, string path, bool required)
            {
                var n = parent?.Get(key);
                if (n == null && required) Missing(path);
                return n;
            }

            public string Str(JsonNode parent, string key, string path, bool required = true)
            {
                var n = Field(parent, key, path, required);
                if (n == null) return null;
                if (n.Kind == JsonKind.Null) { if (required) Missing(path); return null; }
                if (n.Kind != JsonKind.String) { Type(path, "string"); return null; }
                return n.AsString;
            }

            public double? Num(JsonNode parent, string key, string path)
            {
                var n = Field(parent, key, path, true);
                if (n == null) return null;
                if (n.Kind != JsonKind.Number) { Type(path, "number"); return null; }
                return n.AsNumber;
            }

            public JsonNode Obj(JsonNode parent, string key, string path)
            {
                var n = Field(parent, key, path, true);
                if (n == null) return null;
                if (n.Kind != JsonKind.Object) { Type(path, "object"); return null; }
                return n;
            }

            public JsonNode Arr(JsonNode parent, string key, string path)
            {
                var n = Field(parent, key, path, true);
                if (n == null) return null;
                if (n.Kind != JsonKind.Array) { Type(path, "array"); return null; }
                return n;
            }

            public List<string> StrList(JsonNode parent, string key, string path, bool required = true)
            {
                var list = new List<string>();
                var n = Field(parent, key, path, required);
                if (n == null) return list;
                if (n.Kind != JsonKind.Array) { Type(path, "array"); return list; }
                for (int i = 0; i < n.Items.Count; i++)
                {
                    if (n.Items[i].Kind != JsonKind.String) { Type($"{path}[{i}]", "string"); continue; }
                    list.Add(n.Items[i].AsString);
                }
                return list;
            }
        }
    }
}
