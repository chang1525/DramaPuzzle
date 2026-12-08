using System;
using System.Collections.Generic;
using System.Globalization;
using DramaPuzzle.Core.Levels;

namespace DramaPuzzle.Core.Economy
{
    public enum StartResult { Started, Resumed, NeedTicketChoice, NotEnoughGold, OtherAttemptInProgress }
    public enum NoThanksResult { AutoRestart, OutOfTickets }

    /// <summary>
    /// Mọi luật Gold/Ticket/lượt/thưởng/Help (GDD §4.1, §5). Mỗi thao tác chỉ trừ/cấp một lần;
    /// gọi lặp (callback UI lặp, resume) không trừ/cấp thêm.
    /// </summary>
    public sealed partial class Wallet
    {
        readonly PlayerProfile p;
        readonly IClock clock;
        readonly Func<string> newId;

        public PlayerProfile Profile => p;
        public event Action<string, int, int, string, AttemptRecord, string> ResourceChanged;

        void Report(string resource, int delta, int balance, string reason, AttemptRecord attempt = null, string content = null) =>
            ResourceChanged?.Invoke(resource, delta, balance, reason, attempt ?? p.Attempt, content);

        public Wallet(PlayerProfile profile, IClock clock, Func<string> newId = null)
        {
            p = profile ?? throw new ArgumentNullException(nameof(profile));
            this.clock = clock ?? new SystemClock();
            this.newId = newId ?? (() => Guid.NewGuid().ToString("N"));
        }

        public static PlayerProfile NewProfile() => new PlayerProfile { Gold = EconomyConfig.StartGold, Tickets = EconomyConfig.StartTickets };

        // ---------------- Vé
        public void Tick()
        {
            if (p.Tickets >= EconomyConfig.MaxTickets) { p.TicketRegenAnchorUtc = null; return; }
            var now = clock.UtcNow;
            if (p.TicketRegenAnchorUtc == null) { p.TicketRegenAnchorUtc = now; return; }
            var elapsed = now - p.TicketRegenAnchorUtc.Value;
            if (elapsed < TimeSpan.Zero) { p.TicketRegenAnchorUtc = now; return; } // đồng hồ lùi: đếm lại
            var n = (int)(elapsed.Ticks / EconomyConfig.TicketRegen.Ticks);
            if (n <= 0) return;
            int before = p.Tickets;
            p.Tickets = Math.Min(EconomyConfig.MaxTickets, p.Tickets + n);
            p.TicketRegenAnchorUtc = p.Tickets >= EconomyConfig.MaxTickets ? (DateTime?)null : p.TicketRegenAnchorUtc.Value + TimeSpan.FromTicks(EconomyConfig.TicketRegen.Ticks * n);
            Report("ticket", p.Tickets - before, p.Tickets, "regeneration");
        }

        public TimeSpan? NextTicketIn()
        {
            Tick();
            if (p.Tickets >= EconomyConfig.MaxTickets || p.TicketRegenAnchorUtc == null) return null;
            return p.TicketRegenAnchorUtc.Value + EconomyConfig.TicketRegen - clock.UtcNow;
        }

        void SpendTicket(string reason)
        {
            Tick();
            if (p.Tickets <= 0) return;
            if (p.Tickets >= EconomyConfig.MaxTickets) p.TicketRegenAnchorUtc = clock.UtcNow;
            p.Tickets--;
            Report("ticket", -1, p.Tickets, reason);
        }

        public bool TryGrantTicketFromAd()
        {
            Tick();
            if (p.Tickets >= EconomyConfig.MaxTickets) return false;
            var day = clock.UtcNow.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (p.AdTicketDay != day) { p.AdTicketDay = day; p.AdTicketCount = 0; }
            if (p.AdTicketCount >= EconomyConfig.RewardedTicketsPerDay) return false;
            p.AdTicketCount++;
            p.Tickets++;
            if (p.Tickets >= EconomyConfig.MaxTickets) p.TicketRegenAnchorUtc = null;
            Report("ticket", 1, p.Tickets, "rewarded_ticket");
            return true;
        }

        /// <summary>Số lần còn lại hôm nay được xem Rewarded đổi +1 vé (hiện "N LEFT TODAY").</summary>
        public int AdTicketsLeftToday()
        {
            var day = clock.UtcNow.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return p.AdTicketDay != day ? EconomyConfig.RewardedTicketsPerDay : Math.Max(0, EconomyConfig.RewardedTicketsPerDay - p.AdTicketCount);
        }

        // ---------------- Lượt chơi
        public StartResult StartAttempt(string levelId, bool payGold)
        {
            Tick();
            if (p.Attempt != null)
                return p.Attempt.LevelId == levelId ? StartResult.Resumed : StartResult.OtherAttemptInProgress;
            if (p.Tickets > 0)
            {
                p.Attempt = new AttemptRecord { AttemptId = newId(), LevelId = levelId, Entry = EntryType.Ticket };
                return StartResult.Started;
            }
            if (!payGold) return StartResult.NeedTicketChoice;
            if (p.Gold < EconomyConfig.GoldEntryFee) return StartResult.NotEnoughGold;
            p.Gold -= EconomyConfig.GoldEntryFee; // phí vào MỘT lượt, không phải mua vé
            p.Attempt = new AttemptRecord { AttemptId = newId(), LevelId = levelId, Entry = EntryType.GoldPaid };
            Report("gold", -EconomyConfig.GoldEntryFee, p.Gold, "level_entry");
            return StartResult.Started;
        }

        /// <summary>Thua không Continue / Quit / Restart đã xác nhận. Trả true nếu đã trừ 1 vé.</summary>
        public bool EndAttemptAsLoss(string reason = "attempt_loss")
        {
            if (p.Attempt == null) return false;
            bool charged = false;
            if (p.Attempt.Entry == EntryType.Ticket && p.Tickets > 0) { SpendTicket(reason); charged = true; }
            p.Attempt = null;
            return charged;
        }

        /// <summary>No Thanks ở Out of Lives (GDD §4.1): tự chơi lại nếu còn vé, không popup xác nhận.</summary>
        public NoThanksResult NoThanks()
        {
            var levelId = p.Attempt?.LevelId;
            EndAttemptAsLoss("no_thanks");
            if (levelId != null && p.Tickets > 0 && StartAttempt(levelId, false) == StartResult.Started)
                return NoThanksResult.AutoRestart;
            return NoThanksResult.OutOfTickets;
        }

        public bool TryContinueWithGold()
        {
            if (p.Gold < EconomyConfig.ContinueGold) return false;
            p.Gold -= EconomyConfig.ContinueGold;
            Report("gold", -EconomyConfig.ContinueGold, p.Gold, "continue");
            return true;
        }

        /// <summary>Ghi Win trước Main Reveal (GDD §2.3). Trả true nếu là lần hoàn thành đầu.</summary>
        public bool RecordWin(string levelId)
        {
            p.Attempt = null;
            return p.Completed.Add(levelId);
        }

        /// <summary>Cấp thưởng một lần cho lần thắng đầu; replay hoặc gọi lặp → 0.</summary>
        public int ClaimReward(string levelId, Difficulty difficulty, RewardChoice choice)
        {
            if (!p.Completed.Contains(levelId) || p.Rewarded.Contains(levelId)) return 0;
            var gold = EconomyConfig.Reward(difficulty, choice);
            p.Gold += gold;
            p.Rewarded.Add(levelId);
            Report("gold", gold, p.Gold, choice == RewardChoice.ExposeDrama ? "expose_drama" : "let_it_go", content: levelId);
            return gold;
        }

        // ---------------- Shop (mua giả lập — IAP thật ở sau mốc 1)
        public void GrantGoldPack(int packIndex)
        {
            if (packIndex < 0 || packIndex >= EconomyConfig.GoldPacks.Length) return;
            p.Gold += EconomyConfig.GoldPacks[packIndex];
            Report("gold", EconomyConfig.GoldPacks[packIndex], p.Gold, "gold_pack", content: "gold_pack_" + packIndex);
        }

        /// <summary>Welcome Pack mua một lần: 1000 Gold + 5 Note Help + 5 Character Help.</summary>
        public bool TryBuyWelcomePack()
        {
            if (p.WelcomePackBought) return false;
            p.WelcomePackBought = true;
            p.Gold += EconomyConfig.WelcomePackGold;
            p.NoteHints += EconomyConfig.WelcomePackHints;
            p.CharacterHints += EconomyConfig.WelcomePackHints;
            Report("gold", EconomyConfig.WelcomePackGold, p.Gold, "welcome_pack");
            ReportHint(HintType.Note, EconomyConfig.WelcomePackHints, "welcome_pack");
            ReportHint(HintType.Character, EconomyConfig.WelcomePackHints, "welcome_pack");
            return true;
        }

        public void BuyRemoveAds() { p.RemoveAds = true; }

        // ---------------- Help (GDD §5.3)
        public void EnsureHintsUnlocked(int episodeNumber)
        {
            if (p.HintsGranted || episodeNumber < EconomyConfig.HintUnlockEpisode) return;
            p.HintsGranted = true;
            p.CharacterHints += EconomyConfig.HintUnlockGift;
            p.NoteHints += EconomyConfig.HintUnlockGift;
            ReportHint(HintType.Note, EconomyConfig.HintUnlockGift, "hint_unlock_gift");
            ReportHint(HintType.Character, EconomyConfig.HintUnlockGift, "hint_unlock_gift");
        }

        public bool TryUseHint(HintType type)
        {
            if (type == HintType.Character) { if (p.CharacterHints <= 0) return false; p.CharacterHints--; }
            else { if (p.NoteHints <= 0) return false; p.NoteHints--; }
            ReportHint(type, -1, "help_used");
            return true;
        }

        public bool TryBuyHints(HintType type)
        {
            var price = type == HintType.Character ? EconomyConfig.CharacterHintPrice : EconomyConfig.NoteHintPrice;
            if (p.Gold < price) return false;
            p.Gold -= price;
            if (type == HintType.Character) p.CharacterHints += EconomyConfig.HintPackSize; else p.NoteHints += EconomyConfig.HintPackSize;
            Report("gold", -price, p.Gold, type == HintType.Character ? "buy_character_help" : "buy_note_help");
            ReportHint(type, EconomyConfig.HintPackSize, "help_pack");
            return true;
        }

        public void GrantHintFromAd(HintType type) => GrantHint(type, "rewarded_help");

        public void RefundHint(HintType type) => GrantHint(type, "help_refund");

        void GrantHint(HintType type, string reason)
        {
            if (type == HintType.Character) p.CharacterHints++; else p.NoteHints++;
            ReportHint(type, 1, reason);
        }

        void ReportHint(HintType type, int delta, string reason) =>
            Report(type == HintType.Character ? "character_help" : "note_help", delta,
                type == HintType.Character ? p.CharacterHints : p.NoteHints, reason);
    }

    public static class Progression
    {
        /// <summary>Index episode chưa hoàn thành đầu tiên; = Count nếu đã xong hết.</summary>
        public static int FirstUncompletedIndex(IReadOnlyList<string> orderedIds, PlayerProfile p)
        {
            for (int i = 0; i < orderedIds.Count; i++)
                if (!p.Completed.Contains(orderedIds[i])) return i;
            return orderedIds.Count;
        }

        public static bool IsUnlocked(IReadOnlyList<string> orderedIds, int index, PlayerProfile p)
        {
            if (index < 0 || index >= orderedIds.Count) return false;
            return index == 0 || p.Completed.Contains(orderedIds[index]) || p.Completed.Contains(orderedIds[index - 1]);
        }
    }
}
