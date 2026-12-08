using System.Collections.Generic;

namespace DramaPuzzle.Core.Levels
{
    /// <summary>
    /// Chỉnh sửa làm trong Unity (Level Workbench), lưu ở &lt;LevelID&gt;.layout.json cạnh level.json.
    /// level.json gốc giữ nguyên; layout đè lên theo ID nhân vật.
    /// </summary>
    public sealed class LevelLayout
    {
        public int FormatVersion = 1;
        public string LevelId;
        public float CharacterScale = 1f;
        public Dictionary<string, BoardPoint> Positions = new Dictionary<string, BoardPoint>();
        public Dictionary<string, float> ActorScale = new Dictionary<string, float>();
        /// <summary>Tên file ảnh ending chọn tay; null = tự chọn theo luật folder.</summary>
        public string EndingFile;
    }

    public static class LayoutApplier
    {
        public static BoardPoint PositionOf(ActorDef actor, LevelLayout layout)
        {
            if (layout != null && layout.Positions.TryGetValue(actor.Id, out var p)) return p;
            return actor.Position;
        }

        public static float ScaleOf(ActorDef actor, LevelLayout layout)
        {
            if (layout == null) return 1f;
            float s = layout.CharacterScale;
            if (layout.ActorScale.TryGetValue(actor.Id, out var own)) s *= own;
            return s;
        }

        /// <summary>
        /// Tạo layout mới từ vị trí hiện tại trên board: chỉ lưu nhân vật lệch &gt; epsilon so với level.json,
        /// giữ nguyên scale/ending của layout cũ; toạ độ làm tròn 3 chữ số như Level Tool.
        /// </summary>
        public static LevelLayout Capture(LevelDefinition level, LevelLayout baseLayout, IReadOnlyDictionary<string, BoardPoint> current, float epsilon = 0.5f)
        {
            var l = new LevelLayout
            {
                LevelId = level.Id,
                CharacterScale = baseLayout?.CharacterScale ?? 1f,
                EndingFile = baseLayout?.EndingFile,
            };
            if (baseLayout != null)
                foreach (var kv in baseLayout.ActorScale) l.ActorScale[kv.Key] = kv.Value;
            foreach (var kv in current)
            {
                var actor = level.FindActor(kv.Key);
                if (actor == null) continue;
                var p = kv.Value;
                if (System.Math.Abs(p.X - actor.Position.X) <= epsilon && System.Math.Abs(p.Y - actor.Position.Y) <= epsilon) continue;
                l.Positions[kv.Key] = new BoardPoint(Round3(p.X), Round3(p.Y));
            }
            return l;
        }

        static float Round3(float v) => (float)(System.Math.Round(v * 1000.0) / 1000.0);

        public static List<LevelIssue> Check(LevelDefinition level, LevelLayout layout)
        {
            var issues = new List<LevelIssue>();
            if (layout == null) return issues;
            foreach (var kv in layout.Positions)
            {
                var path = $"layout.positions.{kv.Key}";
                if (level.FindActor(kv.Key) == null)
                {
                    issues.Add(LevelIssue.Warning("LAYOUT_UNKNOWN_ID", path, $"Layout có '{kv.Key}' nhưng level không còn nhân vật này; bỏ qua"));
                    continue;
                }
                var p = kv.Value;
                if (float.IsNaN(p.X) || float.IsNaN(p.Y) || p.X < 0 || p.X > LevelValidator.BoardWidth || p.Y < 0 || p.Y > LevelValidator.BoardHeight)
                    issues.Add(LevelIssue.Error("POSITION_OUT_OF_BOARD", path, $"Toạ độ layout {p} nằm ngoài board 1080×1610"));
            }
            foreach (var kv in layout.ActorScale)
                if (level.FindActor(kv.Key) == null)
                    issues.Add(LevelIssue.Warning("LAYOUT_UNKNOWN_ID", $"layout.actorScale.{kv.Key}", $"Layout có '{kv.Key}' nhưng level không còn nhân vật này; bỏ qua"));
            return issues;
        }
    }
}
