using System.Collections.Generic;

namespace DramaPuzzle.Core.Economy
{
    public enum ShameThrow { Love = 0, Egg = 1, Tomato = 2 }

    /// <summary>Mục Hall of Shame của một level (GDD §2.6, §4.2): tên của lượt thắng đầu, bộ đếm 3 món, cờ đã dán / đã xem.</summary>
    public sealed class ShameRecord
    {
        /// <summary>Tên hiển thị của nhân vật trên ảnh, lấy từ nameMap của lượt thắng ĐẦU TIÊN (replay không ghi đè).</summary>
        public string ShownName;
        public int Love, Egg, Tomato;
        /// <summary>Đã dán lên bảng (overlay "Dán lên bảng" đã chạy xong cho ảnh này).</summary>
        public bool Pasted;
        /// <summary>Đã mở xem ở màn kẻ hãm (tắt badge NEW).</summary>
        public bool Seen;

        public int Count(ShameThrow k) => k == ShameThrow.Love ? Love : k == ShameThrow.Egg ? Egg : Tomato;
    }

    /// <summary>Luật dữ liệu Hall of Shame (GDD §2.6, §4.2 · bảng Hall of Shame / Dán lên bảng).</summary>
    public static class HallOfShame
    {
        /// <summary>Ghi khi thắng: lần đầu tạo mục (vào hàng chờ dán), các lần sau giữ nguyên tên đã lưu. Trả true nếu mục mới.</summary>
        public static bool RecordWin(PlayerProfile p, string levelId, string shownName)
        {
            if (string.IsNullOrEmpty(levelId)) return false;
            if (p.Shame.TryGetValue(levelId, out var r))
            {
                if (string.IsNullOrEmpty(r.ShownName) && !string.IsNullOrEmpty(shownName)) r.ShownName = shownName;
                return false;
            }
            p.Shame[levelId] = new ShameRecord { ShownName = shownName };
            return true;
        }

        public static ShameRecord Get(PlayerProfile p, string levelId) =>
            levelId != null && p.Shame.TryGetValue(levelId, out var r) ? r : null;

        /// <summary>Hàng chờ "Dán lên bảng" theo thứ tự level (<paramref name="order"/> = thứ tự catalog).</summary>
        public static List<string> Pending(PlayerProfile p, IEnumerable<string> order)
        {
            var list = new List<string>();
            foreach (var id in order)
                if (p.Shame.TryGetValue(id, out var r) && !r.Pasted && !list.Contains(id)) list.Add(id);
            return list;
        }

        public static void MarkPasted(PlayerProfile p, string levelId)
        {
            if (p.Shame.TryGetValue(levelId, out var r)) r.Pasted = true;
        }

        public static void MarkSeen(PlayerProfile p, string levelId)
        {
            if (p.Shame.TryGetValue(levelId, out var r)) { r.Seen = true; r.Pasted = true; }
        }

        /// <summary>Thả tim / ném trứng / ném cà chua: miễn phí, không giới hạn, đếm vĩnh viễn. Trả bộ đếm mới.</summary>
        public static int Throw(PlayerProfile p, string levelId, ShameThrow kind)
        {
            if (!p.Shame.TryGetValue(levelId, out var r)) p.Shame[levelId] = r = new ShameRecord { Pasted = true, Seen = true };
            switch (kind)
            {
                case ShameThrow.Love: return ++r.Love;
                case ShameThrow.Egg: return ++r.Egg;
                default: return ++r.Tomato;
            }
        }
    }

    /// <summary>
    /// Combo của một nút ném (GDD bảng Hall of Shame, user chốt 08/12/2026): 20 lần bấm liên tiếp = đầy vòng 1 → mốc x20!,
    /// thêm 30 lần (tổng 50) = đầy vòng 2 → x50!! (cú chốt to), sau đó vòng về 0. Ngưng bấm quá <see cref="Decay"/> giây thì vòng tụt về 0.
    /// </summary>
    public sealed class ShameCombo
    {
        public const float Decay = 1f;
        public const int Lap = 20, Max = 50;
        public int Streak { get; private set; }
        float last = float.NegativeInfinity;

        /// <summary>Ghi một lần bấm tại <paramref name="now"/> (giây). Trả mốc vừa đạt: 0 thường, 1 = x20!, 2 = x50!!.</summary>
        public int Tap(float now)
        {
            if (now - last > Decay) Streak = 0;
            last = now;
            Streak++;
            if (Streak >= Max) { Streak = Max; return 2; }
            return Streak == Lap ? 1 : 0;
        }

        /// <summary>Sau cú chốt x10 (hoặc khi vòng tụt) bắt đầu lại từ 0.</summary>
        public void Reset() { Streak = 0; last = float.NegativeInfinity; }

        /// <summary>Tiến độ vòng: 0→1 trong vòng 1 (0..Lap lần bấm), 1→2 trong vòng 2 (Lap..Max).</summary>
        public static float Progress(int streak) =>
            streak <= Lap ? streak / (float)Lap : 1f + (streak - Lap) / (float)(Max - Lap);

        /// <summary>Đã quá thời gian chờ → vòng nên tụt.</summary>
        public bool Expired(float now) => Streak > 0 && now - last > Decay;
    }
}
