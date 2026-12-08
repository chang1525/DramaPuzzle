using System;
using System.Collections.Generic;
using DramaPuzzle.Core.Levels;

namespace DramaPuzzle.Core.Economy
{
    public interface IClock { DateTime UtcNow { get; } }
    public sealed class SystemClock : IClock { public DateTime UtcNow => DateTime.UtcNow; }

    public enum EntryType { Ticket, GoldPaid }
    public enum HintType { Character, Note }
    public enum RewardChoice { LetItGo, ExposeDrama }

    /// <summary>Lượt chơi dở (GDD §7.1): entryType để resume không thu lại phí; SessionJson = SessionSnapshot.</summary>
    public sealed class AttemptRecord
    {
        public string AttemptId;
        public string LevelId;
        public EntryType Entry;
        public string SessionJson;
        public AttemptMetrics Metrics;
    }

    public sealed class AttemptMetrics
    {
        public double ActiveSeconds;
        public int Drops, Correct, Wrong, Misses, Helps, Continues;
        public bool FirstDrag, FirstCorrect, Ready, Partial;
    }

    /// <summary>Bộ đếm quảng cáo cần giữ qua lần mở app (GDD §6.1, §7.1).</summary>
    public sealed class AdState
    {
        public int WinsSinceInterstitial;
        public DateTime? LastInterstitialUtc;
        public List<DateTime> HistoryUtc = new List<DateTime>();
        public DateTime? LastRewardedUtc;
        /// <summary>Thời gian gameplay tích luỹ (giây) — điều kiện "đã chơi ≥ 6 phút".</summary>
        public double GameplaySeconds;
    }

    public sealed class PlayerProfile
    {
        public int FormatVersion = 1;
        public int Gold;
        public int Tickets;
        /// <summary>Mốc bắt đầu đếm 30 phút hồi vé; null khi vé đầy.</summary>
        public DateTime? TicketRegenAnchorUtc;
        public int CharacterHints;
        public int NoteHints;
        public bool HintsGranted;
        public HashSet<string> Completed = new HashSet<string>();
        public HashSet<string> Rewarded = new HashSet<string>();
        /// <summary>Drama Series đã mua (GDD §5.4) và series đã nhận thưởng hoàn thành.</summary>
        public HashSet<string> SeriesUnlocked = new HashSet<string>();
        public HashSet<string> SeriesRewarded = new HashSet<string>();
        /// <summary>Hall of Shame theo levelId (GDD §2.6): tên lượt thắng đầu, bộ đếm tim/trứng/cà chua, đã dán/đã xem.</summary>
        public Dictionary<string, ShameRecord> Shame = new Dictionary<string, ShameRecord>();
        public bool FirstOpenDone;
        public bool Music = true, Sound = true, Vibration = true;
        public bool RemoveAds;
        public bool WelcomePackBought;
        public string AdTicketDay;
        public int AdTicketCount;
        public AttemptRecord Attempt;
        public AdState Ads = new AdState();
    }

    /// <summary>Số đã chốt trong GDD §5. Giữ dạng dữ liệu để cân bằng sau test.</summary>
    public static class EconomyConfig
    {
        public const int StartGold = 150;
        public const int StartTickets = 5;
        public const int MaxTickets = 5;
        public static readonly TimeSpan TicketRegen = TimeSpan.FromMinutes(30);
        public const int GoldEntryFee = 100;
        public const int ContinueGold = 450;
        public const int CharacterHintPrice = 250;
        public const int NoteHintPrice = 400;
        public const int HintPackSize = 3;
        public const int HintUnlockEpisode = 3;
        public const int HintUnlockGift = 3;
        public const int RewardedTicketsPerDay = 2;
        /// <summary>Gói Gold trong Shop theo thứ tự trên Figma (giá ₱29/59/129/249/499/999).</summary>
        public static readonly int[] GoldPacks = { 400, 1000, 2500, 5500, 12000, 26000 };
        public const int WelcomePackGold = 1000, WelcomePackHints = 5;

        public static int Reward(Difficulty d, RewardChoice c)
        {
            switch (d)
            {
                case Difficulty.Normal: return c == RewardChoice.LetItGo ? 15 : 30;
                case Difficulty.Medium: return c == RewardChoice.LetItGo ? 20 : 40;
                case Difficulty.Hard: return c == RewardChoice.LetItGo ? 30 : 50; // 30/50 là chủ đích
                case Difficulty.SuperHard: return c == RewardChoice.LetItGo ? 50 : 100;
                default: return 0;
            }
        }
    }
}
