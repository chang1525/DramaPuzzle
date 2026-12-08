using System;
using DramaPuzzle.Core.Economy;
using NUnit.Framework;

namespace DramaPuzzle.Tests
{
    public class InterstitialPolicyTests
    {
        FakeClock clock;
        AdState ads;
        InterstitialPolicy policy;

        [SetUp]
        public void SetUp()
        {
            clock = new FakeClock();
            ads = new AdState();
            policy = new InterstitialPolicy(ads, clock);
        }

        [Test]
        public void QA18_Levels1to3_Never_Level4NeedsSixMinutes()
        {
            ads.GameplaySeconds = 10000;
            for (int ep = 1; ep <= 3; ep++) Assert.IsFalse(policy.ShouldShow(ep, removeAds: false), "EP" + ep);
            ads.GameplaySeconds = 359;
            Assert.IsFalse(policy.ShouldShow(4, false));
            ads.GameplaySeconds = 360;
            Assert.IsTrue(policy.ShouldShow(4, false));
        }

        void ShowOnce()
        {
            ads.GameplaySeconds = 400;
            Assert.IsTrue(policy.ShouldShow(4, false));
            policy.OnShown();
        }

        [Test]
        public void QA19_AfterFirst_NeedsTwoWinsAnd300Seconds()
        {
            ShowOnce();
            policy.OnWin(); clock.Advance(TimeSpan.FromSeconds(300));
            Assert.IsFalse(policy.ShouldShow(6, false), "1 Win + 300s");
            policy.OnWin();
            clock.Advance(TimeSpan.FromSeconds(-1));
            Assert.IsFalse(policy.ShouldShow(6, false), "2 Win + 299s");
            clock.Advance(TimeSpan.FromSeconds(1));
            Assert.IsTrue(policy.ShouldShow(6, false), "2 Win + 300s");
        }

        [Test]
        public void QA20_RewardedCooldown120()
        {
            ads.GameplaySeconds = 400;
            policy.OnRewardedCompleted();
            clock.Advance(TimeSpan.FromSeconds(119));
            Assert.IsFalse(policy.ShouldShow(4, false));
            clock.Advance(TimeSpan.FromSeconds(1));
            Assert.IsTrue(policy.ShouldShow(4, false));
        }

        [Test]
        public void QA21_SessionCapAnd24hCap()
        {
            for (int i = 0; i < 3; i++)
            {
                if (i > 0) { policy.OnWin(); policy.OnWin(); clock.Advance(TimeSpan.FromSeconds(300)); }
                ShowOnce();
            }
            policy.OnWin(); policy.OnWin(); clock.Advance(TimeSpan.FromSeconds(300));
            Assert.IsFalse(policy.ShouldShow(9, false), "đã 3 lần trong phiên");

            var newSession = new InterstitialPolicy(ads, clock); // mở lại app
            Assert.IsTrue(newSession.ShouldShow(9, false));
            for (int i = 0; i < 5; i++) ads.HistoryUtc.Add(clock.UtcNow.AddHours(-1)); // tổng 8 trong 24h
            Assert.IsFalse(newSession.ShouldShow(9, false), "8 lần trong 24h");
            clock.Advance(TimeSpan.FromHours(24));
            Assert.IsTrue(newSession.ShouldShow(9, false), "cửa sổ trượt đã qua");
        }

        [Test]
        public void QA34_RemoveAdsBlocks()
        {
            ads.GameplaySeconds = 400;
            Assert.IsFalse(policy.ShouldShow(4, removeAds: true));
        }

        [Test]
        public void QA22_NotShownIsNotCounted()
        {
            ads.GameplaySeconds = 400;
            Assert.IsTrue(policy.ShouldShow(4, false)); // xét nhưng no-fill → không gọi OnShown
            Assert.AreEqual(0, ads.HistoryUtc.Count);
            Assert.IsTrue(policy.ShouldShow(5, false), "vẫn là cơ hội 'lần đầu'");
        }
    }
}
