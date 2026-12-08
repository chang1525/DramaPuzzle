using DramaPuzzle.Game.Flow;
using DramaPuzzle.Game.UI.Kit;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DramaPuzzle.Tests
{
    public sealed class ShopMotionTests
    {
        [Test]
        public void ShopTracksKeepBothPulsesTheShineHoldAndIndependentTags()
        {
            Assert.That(ShopMotion.RaysAngle(5f), Is.EqualTo(-20f).Within(0.0001f));
            var package = ShopMotion.WelcomeBox(2.18f);
            Assert.That(package.x, Is.EqualTo(22f).Within(0.0001f));
            Assert.That(package.y, Is.EqualTo(0.96f).Within(0.0001f));
            Assert.That(package.z, Is.EqualTo(1.05f).Within(0.0001f));
            Assert.That(ShopMotion.BuyButtonScale(0.52f), Is.EqualTo(1.07f).Within(0.0001f));
            Assert.That(ShopMotion.BuyButtonScale(3.26f), Is.EqualTo(1.045f).Within(0.0001f));
            Assert.That(ShopMotion.ShineOffset(3.599f), Is.EqualTo(788f).Within(0.001f));
            Assert.That(ShopMotion.ShineOffset(3.6f), Is.EqualTo(0f).Within(0.001f));
            Assert.That(ShopMotion.Discount(1.48f).x, Is.EqualTo(8f).Within(0.001f));
            Assert.That(ShopMotion.Popular(1.48f), Is.EqualTo(new Vector2(0f, 1f)));
            Assert.That(ShopMotion.Popular(1.83f).x, Is.EqualTo(8f).Within(0.001f));
            Assert.That(ShopMotion.BestValue(2.05f).y, Is.EqualTo(1.1f).Within(0.001f));
        }

        [Test]
        public void SharedNavOvershootsAndReversesFromTheDisplayedPose()
        {
            var parent = new GameObject("Nav Test", typeof(RectTransform), typeof(Canvas));
            try
            {
                var art = AssetDatabase.LoadAssetAtPath<FlowArt>("Assets/Art/UI/FlowArt.asset");
                var nav = NavBar.Build(parent.transform, art, null, null, null, null, null);
                var pill = (RectTransform)nav.transform.Find("Selected Pill");
                var home = (RectTransform)nav.transform.Find("Icon - Home");
                var soon = (RectTransform)nav.transform.Find("Tag - Soon");
                var lockedPosition = soon.anchoredPosition;
                Assert.That(pill.anchoredPosition.x, Is.EqualTo(424f));
                Assert.That(home.sizeDelta.x, Is.EqualTo(170f));

                nav.Navigate(NavTab.Shop);
                nav.PoseTransition(0.23f);
                float seenX = pill.anchoredPosition.x;
                Assert.That(seenX, Is.GreaterThan(848f));
                Assert.That(home.sizeDelta.x, Is.LessThan(110f));

                nav.Navigate(NavTab.Home);
                nav.PoseTransition(0f);
                Assert.That(pill.anchoredPosition.x, Is.EqualTo(seenX));
                nav.PoseTransition(NavBar.Duration);
                Assert.That(pill.anchoredPosition.x, Is.EqualTo(424f));
                Assert.That(soon.anchoredPosition, Is.EqualTo(lockedPosition));
                Assert.That(nav.IsTransitioning, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }
    }
}
