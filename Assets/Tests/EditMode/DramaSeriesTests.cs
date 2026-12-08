using System.Linq;
using DramaPuzzle.Core.Economy;
using NUnit.Framework;

namespace DramaPuzzle.Tests
{
    public class DramaSeriesTests
    {
        PlayerProfile p;
        Wallet w;
        SeriesDef party, midnight, love;

        [SetUp]
        public void SetUp()
        {
            p = Wallet.NewProfile();
            w = new Wallet(p, new FakeClock());
            party = DramaSeriesConfig.Find("party_gone_wrong");
            midnight = DramaSeriesConfig.Find("after_midnight");
            love = DramaSeriesConfig.Find("love_and_money");
        }

        [Test]
        public void ConfigMatchesHandoff()
        {
            CollectionAssert.AreEqual(new[] { "L016", "L006", "L007" }, party.LevelIds.ToArray());
            CollectionAssert.AreEqual(new[] { "L015", "L008", "L012" }, midnight.LevelIds.ToArray());
            CollectionAssert.AreEqual(new[] { "L011", "L014" }, love.LevelIds.ToArray());
            Assert.That(party.Price, Is.EqualTo(0));
            Assert.That(midnight.Price, Is.EqualTo(1200));
            Assert.That(love.Price, Is.EqualTo(900));
            var main = new[] { "L001", "L002", "L003", "L005" };
            Assert.That(DramaSeriesConfig.All.SelectMany(s => s.LevelIds).Intersect(main), Is.Empty, "Series không được trùng 4 tập chính");
            Assert.That(DramaSeriesConfig.OfLevel("L008"), Is.SameAs(midnight));
        }

        [Test]
        public void FreeSeriesIsOpenWithoutPaying()
        {
            Assert.That(SeriesProgress.IsUnlocked(party, p), Is.True);
            Assert.That(w.TryUnlockSeries(party), Is.EqualTo(SeriesUnlockResult.AlreadyUnlocked));
            Assert.That(p.Gold, Is.EqualTo(150));
        }

        [Test]
        public void UnlockNeedsEnoughGoldAndChargesOnce()
        {
            p.Gold = 899;
            Assert.That(w.TryUnlockSeries(love), Is.EqualTo(SeriesUnlockResult.NotEnoughGold));
            Assert.That(p.Gold, Is.EqualTo(899));
            Assert.That(SeriesProgress.IsUnlocked(love, p), Is.False);
            p.Gold = 1000;
            Assert.That(w.TryUnlockSeries(love), Is.EqualTo(SeriesUnlockResult.Unlocked));
            Assert.That(p.Gold, Is.EqualTo(100));
            Assert.That(w.TryUnlockSeries(love), Is.EqualTo(SeriesUnlockResult.AlreadyUnlocked));
            Assert.That(p.Gold, Is.EqualTo(100));
        }

        [Test]
        public void EpisodesOpenInOrder()
        {
            Assert.That(SeriesProgress.IsEpisodeOpen(party, 0, p), Is.True);
            Assert.That(SeriesProgress.IsEpisodeOpen(party, 1, p), Is.False);
            p.Completed.Add("L016");
            Assert.That(SeriesProgress.IsEpisodeOpen(party, 1, p), Is.True);
            Assert.That(SeriesProgress.IsEpisodeOpen(party, 2, p), Is.False);
            Assert.That(SeriesProgress.NextIndex(party, p), Is.EqualTo(1));
            Assert.That(SeriesProgress.IsEpisodeOpen(midnight, 0, p), Is.False, "series khoá thì tập 1 cũng khoá");
        }

        [Test]
        public void CompleteRewardPaysOnce()
        {
            Assert.That(w.ClaimSeriesReward(party), Is.EqualTo(0), "chưa xong thì không nhận");
            foreach (var id in party.LevelIds) p.Completed.Add(id);
            Assert.That(SeriesProgress.CanClaim(party, p), Is.True);
            Assert.That(w.ClaimSeriesReward(party), Is.EqualTo(300));
            Assert.That(p.Gold, Is.EqualTo(450));
            Assert.That(w.ClaimSeriesReward(party), Is.EqualTo(0));
            Assert.That(p.Gold, Is.EqualTo(450));
        }

        [Test]
        public void SeriesStateSurvivesSaveLoad()
        {
            p.SeriesUnlocked.Add("after_midnight");
            p.SeriesRewarded.Add("party_gone_wrong");
            var back = ProfileSerializer.FromJson(ProfileSerializer.ToJson(p));
            Assert.That(back.SeriesUnlocked.Contains("after_midnight"), Is.True);
            Assert.That(back.SeriesRewarded.Contains("party_gone_wrong"), Is.True);
        }
    }
}
