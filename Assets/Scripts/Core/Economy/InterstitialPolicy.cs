using System;

namespace DramaPuzzle.Core.Economy
{
    /// <summary>
    /// Luật Interstitial (GDD §6.1). Chỉ xét tại Win sau Main Reveal. Chỉ gọi OnShown khi quảng cáo THẬT SỰ hiện.
    /// Một instance = một phiên chơi (đếm ≤ 3/phiên); AdState lưu qua lần mở app.
    /// </summary>
    public sealed class InterstitialPolicy
    {
        public const int NoAdsUpToEpisode = 3;
        public const double FirstAdMinGameplaySeconds = 360;
        public const int MinWinsBetween = 2;
        public static readonly TimeSpan MinTimeBetween = TimeSpan.FromSeconds(300);
        public static readonly TimeSpan RewardedCooldown = TimeSpan.FromSeconds(120);
        public const int MaxPerSession = 3;
        public const int MaxPer24h = 8;

        readonly AdState s;
        readonly IClock clock;
        int shownThisSession;

        public InterstitialPolicy(AdState state, IClock clock)
        {
            s = state ?? throw new ArgumentNullException(nameof(state));
            this.clock = clock ?? new SystemClock();
        }

        public bool ShouldShow(int episodeNumber, bool removeAds) => Decision(episodeNumber, removeAds) == "eligible";

        public string Decision(int episodeNumber, bool removeAds)
        {
            var now = clock.UtcNow;
            if (removeAds) return "remove_ads";
            if (episodeNumber <= NoAdsUpToEpisode) return "early_episode";
            if (shownThisSession >= MaxPerSession) return "session_cap";
            if (s.HistoryUtc.FindAll(t => now - t < TimeSpan.FromHours(24)).Count >= MaxPer24h) return "daily_cap";
            if (s.LastRewardedUtc.HasValue && now - s.LastRewardedUtc.Value < RewardedCooldown) return "rewarded_cooldown";
            if (s.LastInterstitialUtc == null)
                return s.GameplaySeconds >= FirstAdMinGameplaySeconds ? "eligible" : "initial_gameplay_time";
            if (s.WinsSinceInterstitial < MinWinsBetween) return "wins_cooldown";
            return now - s.LastInterstitialUtc.Value >= MinTimeBetween ? "eligible" : "time_cooldown";
        }

        public void OnWin() => s.WinsSinceInterstitial++;

        public void OnShown()
        {
            var now = clock.UtcNow;
            s.LastInterstitialUtc = now;
            s.WinsSinceInterstitial = 0;
            s.HistoryUtc.Add(now);
            s.HistoryUtc.RemoveAll(t => now - t >= TimeSpan.FromHours(24));
            shownThisSession++;
        }

        public void OnRewardedCompleted() => s.LastRewardedUtc = clock.UtcNow;

        public void AddGameplayTime(double seconds) { if (seconds > 0) s.GameplaySeconds += seconds; }
    }
}
