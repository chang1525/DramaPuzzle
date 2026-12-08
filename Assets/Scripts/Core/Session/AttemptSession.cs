using System;
using DramaPuzzle.Core.Economy;
using DramaPuzzle.Core.Levels;

namespace DramaPuzzle.Core.Session
{
    /// <summary>
    /// Nối lượt chơi dở (PlayerProfile.Attempt) với LevelSession để tắt/mở game giữa chừng vẫn đúng (GDD §7.1):
    /// Store ghi snapshot vào Attempt, TryRestore dựng lại session — null nếu không dùng được (không crash).
    /// </summary>
    public static class AttemptSession
    {
        public static bool Store(PlayerProfile p, LevelSession s)
        {
            if (p?.Attempt == null || s == null || p.Attempt.LevelId != s.Level.Id) return false;
            p.Attempt.SessionJson = SnapshotSerializer.ToJson(s.ToSnapshot());
            return true;
        }

        public static LevelSession TryRestore(PlayerProfile p, LevelDefinition level, LevelLayout layout)
        {
            var a = p?.Attempt;
            if (a == null || a.LevelId != level.Id || string.IsNullOrEmpty(a.SessionJson)) return null;
            try
            {
                var snap = SnapshotSerializer.FromJson(a.SessionJson);
                if (snap.LevelId != level.Id || snap.LevelVersion != level.Version) return null; // level đã đổi phiên bản → chơi lại từ đầu
                return LevelSession.Restore(level, layout, snap);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
