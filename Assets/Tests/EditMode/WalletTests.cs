using System;
using System.Collections.Generic;
using DramaPuzzle.Core.Economy;
using DramaPuzzle.Core.Levels;
using NUnit.Framework;

namespace DramaPuzzle.Tests
{
    public class FakeClock : IClock
    {
        public DateTime UtcNow { get; set; } = new DateTime(2026, 12, 1, 3, 0, 0, DateTimeKind.Utc);
        public void Advance(TimeSpan t) => UtcNow += t;
    }

    public class WalletTests
    {
        FakeClock clock;
        PlayerProfile p;
        Wallet w;

        [SetUp]
        public void SetUp()
        {
            clock = new FakeClock();
            p = Wallet.NewProfile();
            int n = 0;
            w = new Wallet(p, clock, () => "A" + (++n));
        }

        [Test]
        public void QA01_NewProfile()
        {
            Assert.AreEqual(150, p.Gold);
            Assert.AreEqual(5, p.Tickets);
            Assert.IsFalse(p.FirstOpenDone);
            Assert.IsNull(p.Attempt);
        }

        [Test]
        public void Start_WithTicket_IsFreeAndCreatesAttempt()
        {
            Assert.AreEqual(StartResult.Started, w.StartAttempt("L001", payGold: false));
            Assert.AreEqual(5, p.Tickets);
            Assert.AreEqual(EntryType.Ticket, p.Attempt.Entry);
            Assert.AreEqual("L001", p.Attempt.LevelId);
            Assert.AreEqual(StartResult.Resumed, w.StartAttempt("L001", payGold: false), "đang có lượt dở thì resume");
        }

        [Test]
        public void QA11_QuitTicketAttempt_DeductsOnce()
        {
            w.StartAttempt("L001", false);
            Assert.IsTrue(w.EndAttemptAsLoss());
            Assert.AreEqual(4, p.Tickets);
            Assert.IsNull(p.Attempt);
            Assert.IsFalse(w.EndAttemptAsLoss(), "không có lượt thì không trừ lần hai");
            Assert.AreEqual(4, p.Tickets);
        }

        [Test]
        public void QA09_NoThanks_WithTickets_AutoRestarts()
        {
            p.Tickets = 2;
            w.StartAttempt("L001", false);
            var first = p.Attempt.AttemptId;
            Assert.AreEqual(NoThanksResult.AutoRestart, w.NoThanks());
            Assert.AreEqual(1, p.Tickets);
            Assert.AreEqual("L001", p.Attempt.LevelId);
            Assert.AreNotEqual(first, p.Attempt.AttemptId, "lượt mới");
        }

        [Test]
        public void TicketTracking_ReportsRegenAndLossSeparately_OnTheOldAttempt()
        {
            p.Tickets = 1;
            p.TicketRegenAnchorUtc = clock.UtcNow;
            w.StartAttempt("L001", false);
            var old = p.Attempt.AttemptId;
            var changes = new List<(string asset, int delta, int balance, string reason, string attempt)>();
            w.ResourceChanged += (asset, delta, balance, reason, attempt, _) =>
                changes.Add((asset, delta, balance, reason, attempt?.AttemptId));

            clock.Advance(TimeSpan.FromMinutes(31));
            Assert.AreEqual(NoThanksResult.AutoRestart, w.NoThanks());
            Assert.AreNotEqual(old, p.Attempt.AttemptId);
            CollectionAssert.AreEqual(new[]
            {
                ("ticket", 1, 2, "regeneration", old),
                ("ticket", -1, 1, "no_thanks", old),
            }, changes);
        }

        [Test]
        public void QA10_NoThanks_LastTicket_OutOfTickets()
        {
            p.Tickets = 1;
            w.StartAttempt("L001", false);
            Assert.AreEqual(NoThanksResult.OutOfTickets, w.NoThanks());
            Assert.AreEqual(0, p.Tickets);
            Assert.IsNull(p.Attempt);
        }

        [Test]
        public void QA23_GoldPaidEntry_ChargedOnce_LossCostsNothing()
        {
            p.Tickets = 0;
            Assert.AreEqual(StartResult.NeedTicketChoice, w.StartAttempt("L001", payGold: false));
            Assert.AreEqual(StartResult.Started, w.StartAttempt("L001", payGold: true));
            Assert.AreEqual(50, p.Gold);
            Assert.AreEqual(EntryType.GoldPaid, p.Attempt.Entry);
            Assert.AreEqual(StartResult.Resumed, w.StartAttempt("L001", payGold: true), "resume không thu lại");
            Assert.AreEqual(50, p.Gold);
            Assert.AreEqual(NoThanksResult.OutOfTickets, w.NoThanks());
            Assert.AreEqual(50, p.Gold);
            Assert.AreEqual(0, p.Tickets);
        }

        [Test]
        public void QA24_GoldPaid_TicketRegenDuringPlay_NotTakenOnLoss()
        {
            p.Tickets = 0;
            p.TicketRegenAnchorUtc = clock.UtcNow;
            w.StartAttempt("L001", payGold: true);
            clock.Advance(TimeSpan.FromMinutes(31));
            w.Tick();
            Assert.AreEqual(1, p.Tickets);
            Assert.IsFalse(w.EndAttemptAsLoss());
            Assert.AreEqual(1, p.Tickets);
        }

        [Test]
        public void QA35_NotEnoughGold_CannotEnter()
        {
            p.Tickets = 0; p.Gold = 99;
            Assert.AreEqual(StartResult.NotEnoughGold, w.StartAttempt("L001", payGold: true));
            Assert.AreEqual(99, p.Gold);
            Assert.IsNull(p.Attempt);
        }

        [Test]
        public void QA12_TicketRegen_30Min_CapAt5()
        {
            w.StartAttempt("L001", false);
            w.EndAttemptAsLoss(); // 4 vé, bắt đầu hồi
            w.StartAttempt("L001", false);
            w.EndAttemptAsLoss(); // 3 vé
            Assert.AreEqual(TimeSpan.FromMinutes(30), w.NextTicketIn());
            clock.Advance(TimeSpan.FromMinutes(29));
            w.Tick();
            Assert.AreEqual(3, p.Tickets);
            clock.Advance(TimeSpan.FromMinutes(1));
            w.Tick();
            Assert.AreEqual(4, p.Tickets);
            clock.Advance(TimeSpan.FromHours(5));
            w.Tick();
            Assert.AreEqual(5, p.Tickets);
            Assert.IsNull(w.NextTicketIn());
        }

        [Test]
        public void QA08_Continue_WithGold()
        {
            p.Gold = 500;
            Assert.IsTrue(w.TryContinueWithGold());
            Assert.AreEqual(50, p.Gold);
            Assert.IsFalse(w.TryContinueWithGold());
            Assert.AreEqual(50, p.Gold);
        }

        [TestCase(Difficulty.Normal, RewardChoice.LetItGo, 15)]
        [TestCase(Difficulty.Normal, RewardChoice.ExposeDrama, 30)]
        [TestCase(Difficulty.Medium, RewardChoice.LetItGo, 20)]
        [TestCase(Difficulty.Medium, RewardChoice.ExposeDrama, 40)]
        [TestCase(Difficulty.Hard, RewardChoice.LetItGo, 30)]
        [TestCase(Difficulty.Hard, RewardChoice.ExposeDrama, 50)]
        [TestCase(Difficulty.SuperHard, RewardChoice.LetItGo, 50)]
        [TestCase(Difficulty.SuperHard, RewardChoice.ExposeDrama, 100)]
        public void QA13_RewardTable(Difficulty d, RewardChoice c, int gold)
        {
            w.StartAttempt("L001", false);
            Assert.IsTrue(w.RecordWin("L001"));
            Assert.AreEqual(gold, w.ClaimReward("L001", d, c));
            Assert.AreEqual(150 + gold, p.Gold);
            Assert.AreEqual(5, p.Tickets, "thắng không mất vé");
        }

        [Test]
        public void QA14_RewardOnlyOnce_ReplayGetsNothing()
        {
            w.StartAttempt("L001", false);
            w.RecordWin("L001");
            Assert.AreEqual(15, w.ClaimReward("L001", Difficulty.Normal, RewardChoice.LetItGo));
            Assert.AreEqual(0, w.ClaimReward("L001", Difficulty.Normal, RewardChoice.ExposeDrama), "không cấp nhánh thứ hai");
            w.StartAttempt("L001", false);
            Assert.IsFalse(w.RecordWin("L001"), "replay không phải lần thắng đầu");
            Assert.AreEqual(0, w.ClaimReward("L001", Difficulty.Normal, RewardChoice.LetItGo));
            Assert.AreEqual(165, p.Gold);
        }

        [Test]
        public void QA33_RewardNotClaimedYet_StillClaimableLater()
        {
            w.StartAttempt("L001", false);
            w.RecordWin("L001"); // đóng app ở Ending, chưa chọn
            Assert.AreEqual(30, w.ClaimReward("L001", Difficulty.Normal, RewardChoice.ExposeDrama));
        }

        [Test]
        public void Progress_WinUnlocksNext()
        {
            var ids = new[] { "L001", "L002", "L003" };
            Assert.AreEqual(0, Progression.FirstUncompletedIndex(ids, p));
            Assert.IsTrue(Progression.IsUnlocked(ids, 0, p));
            Assert.IsFalse(Progression.IsUnlocked(ids, 1, p));
            w.StartAttempt("L001", false);
            w.RecordWin("L001");
            Assert.IsTrue(Progression.IsUnlocked(ids, 1, p));
            Assert.AreEqual(1, Progression.FirstUncompletedIndex(ids, p));
            Assert.IsNull(p.Attempt, "thắng kết thúc lượt");
        }

        [Test]
        public void QA06_HintsGrantedOnceAtEpisode3()
        {
            w.EnsureHintsUnlocked(2);
            Assert.AreEqual(0, p.CharacterHints);
            w.EnsureHintsUnlocked(3);
            Assert.AreEqual(3, p.CharacterHints);
            Assert.AreEqual(3, p.NoteHints);
            w.EnsureHintsUnlocked(3);
            w.EnsureHintsUnlocked(5);
            Assert.AreEqual(3, p.CharacterHints, "không cấp lại khi replay/restart");
        }

        [Test]
        public void Hints_UseBuyAndAd()
        {
            Assert.IsFalse(w.TryUseHint(HintType.Character));
            p.Gold = 700;
            Assert.IsTrue(w.TryBuyHints(HintType.Note));
            Assert.AreEqual(300, p.Gold);
            Assert.AreEqual(3, p.NoteHints);
            Assert.IsTrue(w.TryBuyHints(HintType.Character));
            Assert.AreEqual(50, p.Gold);
            Assert.IsFalse(w.TryBuyHints(HintType.Character), "không đủ Gold");
            Assert.IsTrue(w.TryUseHint(HintType.Character));
            Assert.AreEqual(2, p.CharacterHints);
            w.GrantHintFromAd(HintType.Character);
            Assert.AreEqual(3, p.CharacterHints);
        }

        [Test]
        public void QA25_TicketFromAd_TwicePerDay_NotWhenFull()
        {
            Assert.IsFalse(w.TryGrantTicketFromAd(), "vé đầy");
            p.Tickets = 1;
            Assert.IsTrue(w.TryGrantTicketFromAd());
            Assert.IsTrue(w.TryGrantTicketFromAd());
            Assert.IsFalse(w.TryGrantTicketFromAd(), "lần 3 trong ngày");
            Assert.AreEqual(3, p.Tickets);
            clock.Advance(TimeSpan.FromDays(1));
            w.Tick();
            Assert.AreEqual(5, p.Tickets, "qua một ngày vé đã tự hồi đầy");
            Assert.IsFalse(w.TryGrantTicketFromAd(), "đầy thì không nhận");
            p.Tickets = 1; p.TicketRegenAnchorUtc = clock.UtcNow;
            Assert.IsTrue(w.TryGrantTicketFromAd(), "ngày mới, giới hạn đã reset");
            Assert.AreEqual(2, p.Tickets);
        }
    }
}
