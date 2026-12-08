using System.Linq;
using DramaPuzzle.Core.Economy;
using NUnit.Framework;

namespace DramaPuzzle.Tests.EditMode
{
    public sealed class HallOfShameTests
    {
        [Test]
        public void FirstWinStoresName_ReplayDoesNotOverwrite()
        {
            var p = new PlayerProfile();
            Assert.IsTrue(HallOfShame.RecordWin(p, "L001", "Sophia"));
            Assert.IsFalse(HallOfShame.RecordWin(p, "L001", "Mia"));
            Assert.AreEqual("Sophia", HallOfShame.Get(p, "L001").ShownName);
        }

        [Test]
        public void PendingQueueFollowsLevelOrder_AndPastedLeaves()
        {
            var p = new PlayerProfile();
            HallOfShame.RecordWin(p, "L003", "A");
            HallOfShame.RecordWin(p, "L001", "B");
            var order = new[] { "L001", "L002", "L003" };
            CollectionAssert.AreEqual(new[] { "L001", "L003" }, HallOfShame.Pending(p, order));
            HallOfShame.MarkPasted(p, "L001");
            CollectionAssert.AreEqual(new[] { "L003" }, HallOfShame.Pending(p, order));
        }

        [Test]
        public void ThrowCountsArePerKindAndPersist()
        {
            var p = new PlayerProfile();
            HallOfShame.RecordWin(p, "L002", "Ghost");
            Assert.AreEqual(1, HallOfShame.Throw(p, "L002", ShameThrow.Egg));
            Assert.AreEqual(2, HallOfShame.Throw(p, "L002", ShameThrow.Egg));
            Assert.AreEqual(1, HallOfShame.Throw(p, "L002", ShameThrow.Love));
            HallOfShame.MarkSeen(p, "L002");
            var back = ProfileSerializer.FromJson(ProfileSerializer.ToJson(p));
            var r = HallOfShame.Get(back, "L002");
            Assert.AreEqual("Ghost", r.ShownName);
            Assert.AreEqual(2, r.Egg); Assert.AreEqual(1, r.Love); Assert.AreEqual(0, r.Tomato);
            Assert.IsTrue(r.Seen); Assert.IsTrue(r.Pasted);
            Assert.AreEqual(0, HallOfShame.Pending(back, new[] { "L002" }).Count);
        }

        [Test]
        public void ComboMilestonesAt20And50_DecayAfter1s()
        {
            var c = new ShameCombo();
            int[] tiers = Enumerable.Range(0, 50).Select(i => c.Tap(i * 0.2f)).ToArray();
            for (int i = 0; i < 50; i++) Assert.AreEqual(i == 19 ? 1 : i == 49 ? 2 : 0, tiers[i], $"lần bấm {i + 1}");
            Assert.AreEqual(0.5f, ShameCombo.Progress(10), 1e-4f);
            Assert.AreEqual(1f, ShameCombo.Progress(20), 1e-4f);
            Assert.AreEqual(1.5f, ShameCombo.Progress(35), 1e-4f);
            Assert.AreEqual(2f, ShameCombo.Progress(50), 1e-4f);
            c.Reset();
            c.Tap(0f); c.Tap(0.5f);
            Assert.IsFalse(c.Expired(1.2f));
            Assert.IsTrue(c.Expired(1.6f));
            Assert.AreEqual(0, c.Tap(2f));
            Assert.AreEqual(1, c.Streak); // ngưng > 1 s → vòng tụt về 0 rồi tính lại
        }

        [Test]
        public void OldProfileWithoutShameLoads()
        {
            var p = ProfileSerializer.FromJson("{\"gold\":10}");
            Assert.AreEqual(0, p.Shame.Count);
        }
    }
}
