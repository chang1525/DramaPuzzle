using System.Collections.Generic;
using DramaPuzzle.Core.Economy;
using DramaPuzzle.Core.Levels;
using DramaPuzzle.Core.Session;
using NUnit.Framework;

namespace DramaPuzzle.Tests
{
    /// <summary>P3: chọn tập, chuyển level L001 → L002, lưu/khôi phục lượt dở.</summary>
    public class FlowTests
    {
        static readonly string[] Ids = { "L001", "L002", "L003" };
        static readonly bool[] Playable = { true, true, false };

        static LevelDefinition Parse(string json)
        {
            var r = LevelParser.Parse(json);
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Issues));
            return r.Level;
        }

        // ---------------- Chọn tập
        [Test]
        public void Current_FreshProfile_IsFirstEpisode() =>
            Assert.AreEqual(0, EpisodeFlow.CurrentIndex(Ids, Playable, Wallet.NewProfile()));

        [Test]
        public void Current_AfterLevel1_IsLevel2()
        {
            var p = Wallet.NewProfile(); p.Completed.Add("L001");
            Assert.AreEqual(1, EpisodeFlow.CurrentIndex(Ids, Playable, p));
        }

        [Test]
        public void Current_AllPlayableDone_StaysOnLastPlayable()
        {
            var p = Wallet.NewProfile(); p.Completed.Add("L001"); p.Completed.Add("L002");
            Assert.AreEqual(1, EpisodeFlow.CurrentIndex(Ids, Playable, p));
        }

        [Test]
        public void Next_AfterLevel1_IsLevel2_AfterLevel2_IsNone()
        {
            Assert.AreEqual(1, EpisodeFlow.NextPlayableAfter(Playable, 0));
            Assert.AreEqual(-1, EpisodeFlow.NextPlayableAfter(Playable, 1)); // L003 chưa playable → về Main
        }

        [Test]
        public void CanPlay_RespectsLockAndPlayableFlag()
        {
            var p = Wallet.NewProfile();
            Assert.IsTrue(EpisodeFlow.CanPlay(Ids, Playable, 0, p));
            Assert.IsFalse(EpisodeFlow.CanPlay(Ids, Playable, 1, p), "L002 khoá tới khi xong L001");
            p.Completed.Add("L001");
            Assert.IsTrue(EpisodeFlow.CanPlay(Ids, Playable, 1, p));
            p.Completed.Add("L002");
            Assert.IsFalse(EpisodeFlow.CanPlay(Ids, Playable, 2, p), "L003 mở khoá nhưng chưa playable");
            Assert.IsFalse(EpisodeFlow.CanPlay(Ids, Playable, 5, p));
        }

        [Test]
        public void Transition_WinLevel1_ThenStartLevel2_FreshAttempt()
        {
            var w = new Wallet(Wallet.NewProfile(), new FakeClock());
            Assert.AreEqual(StartResult.Started, w.StartAttempt("L001", false));
            Assert.IsTrue(w.RecordWin("L001"));
            Assert.IsNull(w.Profile.Attempt);
            Assert.AreEqual(StartResult.Started, w.StartAttempt("L002", false));
            Assert.AreEqual("L002", w.Profile.Attempt.LevelId);
            Assert.AreEqual(5, w.Profile.Tickets, "vào lượt bằng vé không trừ lúc bắt đầu");
        }

        [Test]
        public void AdTicketsLeftToday_CountsDownAndResetsNextDay()
        {
            var clock = new FakeClock();
            var p = Wallet.NewProfile(); p.Tickets = 0;
            var w = new Wallet(p, clock);
            Assert.AreEqual(2, w.AdTicketsLeftToday());
            Assert.IsTrue(w.TryGrantTicketFromAd());
            Assert.AreEqual(1, w.AdTicketsLeftToday());
            Assert.IsTrue(w.TryGrantTicketFromAd());
            Assert.AreEqual(0, w.AdTicketsLeftToday());
            clock.Advance(System.TimeSpan.FromHours(30));
            Assert.AreEqual(2, w.AdTicketsLeftToday());
        }

        // ---------------- Shop
        [Test]
        public void Shop_GoldPack_AddsGold_WelcomePackOnce_RemoveAdsSticks()
        {
            var w = new Wallet(Wallet.NewProfile(), new FakeClock());
            w.GrantGoldPack(1);
            Assert.AreEqual(150 + 1000, w.Profile.Gold);
            w.GrantGoldPack(99); // ngoài khoảng: bỏ qua
            Assert.AreEqual(1150, w.Profile.Gold);
            Assert.IsTrue(w.TryBuyWelcomePack());
            Assert.AreEqual(2150, w.Profile.Gold);
            Assert.AreEqual(5, w.Profile.NoteHints); Assert.AreEqual(5, w.Profile.CharacterHints);
            Assert.IsFalse(w.TryBuyWelcomePack(), "chỉ mua được một lần");
            Assert.AreEqual(2150, w.Profile.Gold);
            w.BuyRemoveAds();
            var back = ProfileSerializer.FromJson(ProfileSerializer.ToJson(w.Profile));
            Assert.IsTrue(back.RemoveAds); Assert.IsTrue(back.WelcomePackBought); Assert.AreEqual(2150, back.Gold);
        }

        // ---------------- Lưu / khôi phục
        [Test]
        public void Resume_AfterJsonRoundTrip_KeepsProgressLivesNamesAndDoesNotChargeTicket()
        {
            var lv = Parse(TestFixtures.L001);
            var w = new Wallet(Wallet.NewProfile(), new FakeClock());
            w.StartAttempt("L001", false);
            var names = NameAssigner.Assign(lv, new System.Random(3));
            var s = new LevelSession(lv, null, names);
            s.Drop("M01", LayoutApplier.PositionOf(lv.FindActor("M01"), null));
            Assert.IsTrue(AttemptSession.Store(w.Profile, s));

            // "tắt game": ghi/đọc profile
            var loaded = ProfileSerializer.FromJson(ProfileSerializer.ToJson(w.Profile));
            var w2 = new Wallet(loaded, new FakeClock());
            Assert.AreEqual(StartResult.Resumed, w2.StartAttempt("L001", false));
            Assert.AreEqual(5, loaded.Tickets);
            var r = AttemptSession.TryRestore(loaded, lv, null);
            Assert.IsNotNull(r);
            Assert.IsTrue(r.IsPlaced("M01"));
            Assert.IsFalse(r.IsPlaced("M02"));
            Assert.AreEqual(s.Lives, r.Lives);
            CollectionAssert.AreEqual(s.Names, r.Names);
        }

        [Test]
        public void Resume_KeepsLostLife()
        {
            var lv = Parse(TestFixtures.L001);
            var w = new Wallet(Wallet.NewProfile(), new FakeClock());
            w.StartAttempt("L001", false);
            var s = new LevelSession(lv, null, NameAssigner.Assign(lv, new System.Random(1)));
            // thả M01 vào slot của M02 → Sai, mất 1 tim
            var slotM02 = LayoutApplier.PositionOf(lv.FindActor("M02"), null);
            Assert.AreEqual(DropResult.Wrong, s.Drop("M01", slotM02).Result);
            AttemptSession.Store(w.Profile, s);
            var r = AttemptSession.TryRestore(ProfileSerializer.FromJson(ProfileSerializer.ToJson(w.Profile)), lv, null);
            Assert.AreEqual(LevelSession.MaxLives - 1, r.Lives);
        }

        [Test]
        public void Restore_ReturnsNull_WhenNoAttemptOtherLevelOrVersionChanged()
        {
            var lv = Parse(TestFixtures.L001);
            var p = Wallet.NewProfile();
            Assert.IsNull(AttemptSession.TryRestore(p, lv, null), "chưa có lượt");
            var w = new Wallet(p, new FakeClock());
            w.StartAttempt("L001", false);
            Assert.IsNull(AttemptSession.TryRestore(p, lv, null), "lượt chưa lưu snapshot");
            var s = new LevelSession(lv, null, NameAssigner.Assign(lv, new System.Random(1)));
            AttemptSession.Store(p, s);
            Assert.IsNull(AttemptSession.TryRestore(p, Parse(TestFixtures.L002), null), "level khác");
            p.Attempt.SessionJson = p.Attempt.SessionJson.Replace(lv.Version, lv.Version + "-old");
            Assert.IsNull(AttemptSession.TryRestore(p, lv, null), "phiên bản level đã đổi");
            p.Attempt.SessionJson = "{không phải json";
            Assert.IsNull(AttemptSession.TryRestore(p, lv, null), "snapshot hỏng không crash");
        }

        [Test]
        public void Store_IgnoresSessionOfAnotherLevel()
        {
            var p = Wallet.NewProfile();
            new Wallet(p, new FakeClock()).StartAttempt("L002", false);
            var s = new LevelSession(Parse(TestFixtures.L001), null, NameAssigner.Assign(Parse(TestFixtures.L001), new System.Random(1)));
            Assert.IsFalse(AttemptSession.Store(p, s));
            Assert.IsNull(p.Attempt.SessionJson);
        }
    }
}
