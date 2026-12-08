using System;
using System.IO;
using DramaPuzzle.Core.Economy;
using DramaPuzzle.Game.Save;
using NUnit.Framework;

namespace DramaPuzzle.Tests
{
    public class ProfileStoreTests
    {
        string dir;
        [SetUp] public void SetUp() { dir = Path.Combine(Path.GetTempPath(), "dp_save_" + Guid.NewGuid().ToString("N")); }
        [TearDown] public void TearDown() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

        [Test]
        public void Serializer_RoundTripsAllFields()
        {
            var p = Wallet.NewProfile();
            p.Gold = 321; p.Tickets = 2; p.TicketRegenAnchorUtc = new DateTime(2026, 12, 1, 4, 5, 6, DateTimeKind.Utc);
            p.CharacterHints = 4; p.NoteHints = 1; p.HintsGranted = true; p.FirstOpenDone = true;
            p.Completed.Add("L001"); p.Rewarded.Add("L001");
            p.Music = false; p.Sound = true; p.Vibration = false; p.RemoveAds = true;
            p.AdTicketDay = "2026-12-01"; p.AdTicketCount = 1;
            p.Attempt = new AttemptRecord { AttemptId = "A9", LevelId = "L002", Entry = EntryType.GoldPaid, SessionJson = "{\"x\":1}" };
            p.Attempt.Metrics = new AttemptMetrics
            {
                ActiveSeconds = 12.5, Drops = 6, Correct = 2, Wrong = 3, Misses = 1, Helps = 2, Continues = 1,
                Ready = true, FirstDrag = true, FirstCorrect = true, Partial = true,
            };
            p.Ads.GameplaySeconds = 123.5; p.Ads.WinsSinceInterstitial = 1;
            p.Ads.LastInterstitialUtc = p.TicketRegenAnchorUtc; p.Ads.LastRewardedUtc = p.TicketRegenAnchorUtc;
            p.Ads.HistoryUtc.Add(p.TicketRegenAnchorUtc.Value);

            var b = ProfileSerializer.FromJson(ProfileSerializer.ToJson(p));
            Assert.AreEqual(321, b.Gold); Assert.AreEqual(2, b.Tickets);
            Assert.AreEqual(p.TicketRegenAnchorUtc, b.TicketRegenAnchorUtc);
            Assert.AreEqual(DateTimeKind.Utc, b.TicketRegenAnchorUtc.Value.Kind);
            Assert.AreEqual(4, b.CharacterHints); Assert.AreEqual(1, b.NoteHints);
            Assert.IsTrue(b.HintsGranted && b.FirstOpenDone && b.RemoveAds);
            CollectionAssert.AreEquivalent(new[] { "L001" }, b.Completed);
            CollectionAssert.AreEquivalent(new[] { "L001" }, b.Rewarded);
            Assert.IsFalse(b.Music); Assert.IsTrue(b.Sound); Assert.IsFalse(b.Vibration);
            Assert.AreEqual("2026-12-01", b.AdTicketDay); Assert.AreEqual(1, b.AdTicketCount);
            Assert.AreEqual("A9", b.Attempt.AttemptId); Assert.AreEqual(EntryType.GoldPaid, b.Attempt.Entry);
            Assert.AreEqual("{\"x\":1}", b.Attempt.SessionJson);
            var stats = b.Attempt.Metrics;
            Assert.AreEqual(12.5, stats.ActiveSeconds);
            CollectionAssert.AreEqual(new[] { 6, 2, 3, 1, 2, 1 },
                new[] { stats.Drops, stats.Correct, stats.Wrong, stats.Misses, stats.Helps, stats.Continues });
            Assert.IsTrue(stats.Ready && stats.FirstDrag && stats.FirstCorrect && stats.Partial);
            Assert.AreEqual(123.5, b.Ads.GameplaySeconds); Assert.AreEqual(1, b.Ads.WinsSinceInterstitial);
            Assert.AreEqual(1, b.Ads.HistoryUtc.Count);
        }

        [Test]
        public void Serializer_RestoresLegacyAttemptWithoutTrackingMetrics()
        {
            var p = ProfileSerializer.FromJson("{\"attempt\":{\"attemptId\":\"old\",\"levelId\":\"L001\"}}");
            Assert.AreEqual("old", p.Attempt.AttemptId);
            Assert.IsNull(p.Attempt.Metrics);
        }

        [Test]
        public void Store_MissingFile_GivesNewProfile_ThenSavesAndLoads()
        {
            var store = new ProfileStore(dir);
            var p = store.Load();
            Assert.AreEqual(150, p.Gold);
            p.Gold = 999;
            store.Save(p);
            Assert.AreEqual(999, new ProfileStore(dir).Load().Gold);
            Assert.IsFalse(File.Exists(Path.Combine(dir, ProfileStore.FileName + ".tmp")));
        }

        [Test]
        public void Store_CorruptFile_KeptAsBackup_NewProfileReturned()
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, ProfileStore.FileName), "{ broken");
            var p = new ProfileStore(dir).Load();
            Assert.AreEqual(150, p.Gold);
            Assert.IsTrue(File.Exists(Path.Combine(dir, ProfileStore.FileName + ".corrupt")));
        }
    }
}
