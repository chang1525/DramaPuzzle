using System.Collections.Generic;
using DramaPuzzle.Core.Economy;

namespace DramaPuzzle.Core.Levels
{
    /// <summary>
    /// Luật chọn tập cho Main và chuyển level (thiết kế §5.5, §8.1): danh sách tập theo thứ tự catalog,
    /// mỗi tập có cờ playable riêng với trạng thái mở khoá theo tiến độ (Progression).
    /// </summary>
    public static class EpisodeFlow
    {
        /// <summary>Tập Main hiển thị: tập chơi được đầu tiên chưa hoàn thành; xong hết thì tập chơi được cuối; -1 nếu không có tập nào.</summary>
        public static int CurrentIndex(IReadOnlyList<string> ids, IReadOnlyList<bool> playable, PlayerProfile p)
        {
            int last = -1;
            for (int i = 0; i < ids.Count; i++)
            {
                if (!playable[i]) continue;
                last = i;
                if (!p.Completed.Contains(ids[i])) return i;
            }
            return last;
        }

        /// <summary>Tập chơi được kế tiếp sau index; -1 nếu không còn (thắng tập cuối → về Main).</summary>
        public static int NextPlayableAfter(IReadOnlyList<bool> playable, int index)
        {
            for (int i = index + 1; i < playable.Count; i++) if (playable[i]) return i;
            return -1;
        }

        /// <summary>Bấm chơi được: có nội dung (playable) và đã mở khoá theo tiến độ.</summary>
        public static bool CanPlay(IReadOnlyList<string> ids, IReadOnlyList<bool> playable, int index, PlayerProfile p) =>
            index >= 0 && index < ids.Count && playable[index] && Progression.IsUnlocked(ids, index, p);
    }
}
