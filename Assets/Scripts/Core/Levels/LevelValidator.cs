using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DramaPuzzle.Core.Levels
{
    /// <summary>
    /// Kiểm tra logic level theo GDD §3.1–3.3. Chỉ báo lỗi, không tự sửa dữ liệu.
    /// Thắng = đủ mọi Movable, nên revealWhenPlaced lệch chỉ là cảnh báo.
    /// </summary>
    public static class LevelValidator
    {
        public const string SupportedSchema = "drama-level-runtime-2.3";
        public const int MaxClueDepth = 4;
        public const float BoardWidth = 1080f;
        public const float BoardHeight = 1610f;

        static readonly Regex MovableId = new Regex(@"^M\d{2,}$");
        static readonly Regex FixedId = new Regex(@"^F\d{2,}$");
        static readonly Regex ClueId = new Regex(@"^CL\d{2,}(\.\d+)*$"); // clue con CL04.1, CL04.1.1 (GDD có clue con)
        static readonly Regex Token = new Regex(@"\{([^{}]+)\}");

        public static List<LevelIssue> Validate(LevelDefinition level, IAssetLookup assets)
        {
            var issues = new List<LevelIssue>();
            void Err(string code, string path, string msg) => issues.Add(LevelIssue.Error(code, path, msg));
            void Warn(string code, string path, string msg) => issues.Add(LevelIssue.Warning(code, path, msg));

            if (level.SchemaVersion != SupportedSchema)
                Err("SCHEMA_VERSION", "schemaVersion", $"Cần '{SupportedSchema}', gặp '{level.SchemaVersion}'");

            // ---- Actors
            var actorIds = new HashSet<string>();
            var movableIds = new HashSet<string>(level.Movables.Select(a => a.Id));
            for (int i = 0; i < level.Actors.Count; i++)
            {
                var a = level.Actors[i];
                var p = $"characters[{i}]";
                if (!actorIds.Add(a.Id)) Err("ID_DUPLICATE", p + ".id", $"ID nhân vật '{a.Id}' bị trùng");
                var okFormat = a.Type == ActorType.Movable ? MovableId.IsMatch(a.Id ?? "") : FixedId.IsMatch(a.Id ?? "");
                if (!okFormat) Err("ID_FORMAT", p + ".id", $"'{a.Id}' không đúng dạng cho {(a.Type == ActorType.Movable ? "MOVABLE (Mxx)" : "FIXED (Fxx)")}");

                var posKey = a.Type == ActorType.Movable ? "correctPosition" : "position";
                var x = a.Position.X; var y = a.Position.Y;
                if (float.IsNaN(x) || float.IsNaN(y) || x < 0 || x > BoardWidth || y < 0 || y > BoardHeight)
                    Err("POSITION_OUT_OF_BOARD", $"{p}.{posKey}", $"Toạ độ {a.Position} nằm ngoài board 1080×1610");

                if (assets != null && !string.IsNullOrEmpty(a.InitialAssetId) && !assets.HasCharacterSprite(a.Id, a.InitialAssetId))
                    Err("ASSET_MISSING", p + ".assets.initial", $"Thiếu sprite Characters/{a.Id}/{a.InitialAssetId}.png");

                for (int e = 0; e < a.Reactions.Count; e++)
                {
                    var ev = a.Reactions[e];
                    var ep = $"{p}.reactionEvents[{e}]";
                    if (ev.WhenPlaced.Count == 0) Err("CONDITION_EMPTY", ep + ".whenPlaced", "Reaction không có điều kiện");
                    for (int k = 0; k < ev.WhenPlaced.Count; k++)
                        if (!movableIds.Contains(ev.WhenPlaced[k]))
                            Err("CONDITION_UNKNOWN_ID", $"{ep}.whenPlaced[{k}]", $"'{ev.WhenPlaced[k]}' không phải Movable của level");
                    if (ev.Steps.Count == 0) Err("STEPS_EMPTY", ep + ".steps", "Reaction không có step");
                    for (int s = 0; s < ev.Steps.Count; s++)
                    {
                        var st = ev.Steps[s];
                        if (float.IsNaN(st.Duration) || st.Duration <= 0)
                            Err("STEP_DURATION", $"{ep}.steps[{s}].duration", $"duration phải > 0, gặp {st.Duration}");
                        if (assets != null && !string.IsNullOrEmpty(st.AssetId) && !assets.HasCharacterSprite(a.Id, st.AssetId))
                            Err("ASSET_MISSING", $"{ep}.steps[{s}].assetId", $"Thiếu sprite Characters/{a.Id}/{st.AssetId}.png");
                    }
                    if (ev.Steps.Count > 0 && ev.EndAssetId != null && ev.EndAssetId != ev.Steps[ev.Steps.Count - 1].AssetId)
                        Warn("END_ASSET_MISMATCH", ep + ".endAssetId", $"endAssetId '{ev.EndAssetId}' khác step cuối '{ev.Steps[ev.Steps.Count - 1].AssetId}'; game giữ pose step cuối");
                }
            }
            if (movableIds.Count == 0) Err("NO_MOVABLE", "characters", "Level cần ít nhất một Movable");

            // ---- Clues
            var clueIds = new HashSet<string>();
            for (int i = 0; i < level.Clues.Count; i++)
            {
                var c = level.Clues[i];
                var p = $"clues[{i}]";
                if (!clueIds.Add(c.Id)) Err("ID_DUPLICATE", p + ".id", $"ID clue '{c.Id}' bị trùng");
                if (!ClueId.IsMatch(c.Id ?? "")) Err("ID_FORMAT", p + ".id", $"'{c.Id}' không đúng dạng CLxx");
                if (c.CompleteWhenPlaced.Count == 0) Err("CONDITION_EMPTY", p + ".completeWhenPlaced", "Clue không có điều kiện hoàn thành");
                for (int k = 0; k < c.CompleteWhenPlaced.Count; k++)
                    if (!movableIds.Contains(c.CompleteWhenPlaced[k]))
                        Err("CONDITION_UNKNOWN_ID", $"{p}.completeWhenPlaced[{k}]", $"'{c.CompleteWhenPlaced[k]}' không phải Movable của level");
                CheckTokens(c.Text, p + ".text", actorIds, issues);
            }
            if (!level.Clues.Any(c => c.ParentId == null)) Err("NO_ROOT_CLUE", "clues", "Level cần ít nhất một clue gốc");

            for (int i = 0; i < level.Clues.Count; i++)
            {
                var c = level.Clues[i];
                if (c.ParentId == null) continue;
                if (!clueIds.Contains(c.ParentId))
                {
                    Err("CLUE_PARENT_MISSING", $"clues[{i}].parentId", $"Clue cha '{c.ParentId}' không tồn tại");
                    continue;
                }
                int depth = 1;
                var seen = new HashSet<string> { c.Id };
                var cur = c;
                bool cycle = false;
                while (cur.ParentId != null)
                {
                    if (!seen.Add(cur.ParentId)) { cycle = true; break; }
                    cur = level.FindClue(cur.ParentId);
                    if (cur == null) break;
                    depth++;
                }
                if (cycle) Err("CLUE_CYCLE", $"clues[{i}].parentId", $"Clue '{c.Id}' nằm trong vòng lặp cha–con");
                else if (depth > MaxClueDepth) Err("CLUE_DEPTH", $"clues[{i}]", $"Clue '{c.Id}' sâu {depth} tầng (tối đa {MaxClueDepth})");
            }

            // ---- Text tokens
            CheckTokens(level.DramaHook, "level.dramaHook", actorIds, issues);
            CheckTokens(level.RevealText, "dramaReveal.text", actorIds, issues);
            CheckTokens(level.EndingText, "ending.endingText", actorIds, issues);
            CheckTokens(level.EndingCta, "ending.cta", actorIds, issues);

            // ---- Reveal
            if (!movableIds.SetEquals(level.RevealWhenPlaced))
                Warn("REVEAL_NOT_ALL_MOVABLES", "dramaReveal.revealWhenPlaced",
                    "revealWhenPlaced khác toàn bộ Movable; game vẫn chỉ thắng khi đặt đủ mọi Movable (GDD §2.3)");

            // ---- Assets
            if (assets != null)
            {
                if (!string.IsNullOrEmpty(level.BackgroundAssetId) && !assets.HasBackground(level.BackgroundAssetId))
                    Err("ASSET_MISSING", "scene.backgroundAssetId", $"Thiếu Background/{level.BackgroundAssetId}.png");
                if (assets.EndingImageCount == 0)
                    Err("ENDING_MISSING", "ending.imageAssetId", "Folder 'Ending Image' không có ảnh");
                else if (assets.EndingImageCount > 1 && !assets.HasEndingNamed(level.EndingImageAssetId))
                    Warn("ENDING_AMBIGUOUS", "ending.imageAssetId", "Folder 'Ending Image' có nhiều ảnh, không ảnh nào trùng tên; chọn ảnh trong Workbench");
            }

            return issues;
        }

        static void CheckTokens(string text, string path, HashSet<string> actorIds, List<LevelIssue> issues)
        {
            if (string.IsNullOrEmpty(text)) return;
            foreach (Match m in Token.Matches(text))
            {
                var id = m.Groups[1].Value;
                if (!actorIds.Contains(id))
                    issues.Add(LevelIssue.Error("TOKEN_UNKNOWN_ID", path, $"Token '{{{id}}}' không trỏ tới nhân vật nào"));
            }
        }
    }
}
