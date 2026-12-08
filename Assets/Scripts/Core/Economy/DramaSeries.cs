using System.Collections.Generic;
using System.Linq;

namespace DramaPuzzle.Core.Economy
{
    /// <summary>Một Drama Series (GDD §5.4): mua một lần mở cả bộ, tập chơi theo thứ tự, xong cả bộ +300 Gold một lần.</summary>
    public sealed class SeriesDef
    {
        public readonly string Id, Title, Genre;
        public readonly int Price;
        public readonly IReadOnlyList<string> LevelIds;
        public readonly IReadOnlyList<string> EpisodeTitles;

        public SeriesDef(string id, string title, string genre, int price, string[] levelIds, string[] episodeTitles)
        {
            Id = id; Title = title; Genre = genre; Price = price; LevelIds = levelIds; EpisodeTitles = episodeTitles;
        }
    }

    public enum SeriesUnlockResult { Unlocked, AlreadyUnlocked, NotEnoughGold }

    public static class DramaSeriesConfig
    {
        public const int CompleteReward = 300;

        /// <summary>Danh sách series (handoff 8/12): chỉ level không trùng 4 tập chính L001/L002/L003/L005.</summary>
        public static readonly IReadOnlyList<SeriesDef> All = new[]
        {
            new SeriesDef("party_gone_wrong", "PARTY GONE WRONG", "Party drama", 0,
                new[] { "L016", "L006", "L007" }, new[] { "Poisoned Host", "Cake Thief", "Lab Secrets" }),
            new SeriesDef("after_midnight", "AFTER MIDNIGHT", "Spooky drama", 1200,
                new[] { "L015", "L008", "L012" }, new[] { "UFO Concert", "Cut the Rope", "Princess Bed" }),
            new SeriesDef("love_and_money", "LOVE & MONEY", "Love drama", 900,
                new[] { "L011", "L014" }, new[] { "Wedding Exes", "Missing Wages" }),
        };

        public static SeriesDef Find(string id) => All.FirstOrDefault(s => s.Id == id);
        public static SeriesDef OfLevel(string levelId) => All.FirstOrDefault(s => s.LevelIds.Contains(levelId));
    }

    public static class SeriesProgress
    {
        public static bool IsUnlocked(SeriesDef s, PlayerProfile p) => s.Price <= 0 || p.SeriesUnlocked.Contains(s.Id);
        public static int DoneCount(SeriesDef s, PlayerProfile p) => s.LevelIds.Count(p.Completed.Contains);
        public static bool IsComplete(SeriesDef s, PlayerProfile p) => DoneCount(s, p) == s.LevelIds.Count;
        /// <summary>Tập sau khoá tới khi xong tập trước.</summary>
        public static bool IsEpisodeOpen(SeriesDef s, int index, PlayerProfile p) =>
            IsUnlocked(s, p) && (index == 0 || p.Completed.Contains(s.LevelIds[index - 1]));
        public static int NextIndex(SeriesDef s, PlayerProfile p)
        {
            for (int i = 0; i < s.LevelIds.Count; i++) if (!p.Completed.Contains(s.LevelIds[i])) return i;
            return -1;
        }
        public static bool CanClaim(SeriesDef s, PlayerProfile p) => IsComplete(s, p) && !p.SeriesRewarded.Contains(s.Id);
    }

    public sealed partial class Wallet
    {
        /// <summary>Trả Gold một lần mở cả series. Thiếu Gold thì không trừ.</summary>
        public SeriesUnlockResult TryUnlockSeries(SeriesDef s)
        {
            if (SeriesProgress.IsUnlocked(s, p)) return SeriesUnlockResult.AlreadyUnlocked;
            if (p.Gold < s.Price) return SeriesUnlockResult.NotEnoughGold;
            p.Gold -= s.Price;
            p.SeriesUnlocked.Add(s.Id);
            Report("gold", -s.Price, p.Gold, "series_unlock", content: s.Id);
            return SeriesUnlockResult.Unlocked;
        }

        /// <summary>+300 Gold một lần khi xong mọi tập; replay/gọi lặp → 0.</summary>
        public int ClaimSeriesReward(SeriesDef s)
        {
            if (!SeriesProgress.CanClaim(s, p)) return 0;
            p.Gold += DramaSeriesConfig.CompleteReward;
            p.SeriesRewarded.Add(s.Id);
            Report("gold", DramaSeriesConfig.CompleteReward, p.Gold, "series_reward", content: s.Id);
            return DramaSeriesConfig.CompleteReward;
        }
    }
}
