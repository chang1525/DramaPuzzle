using DramaPuzzle.Game.Board;
using DramaPuzzle.Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using Track = DramaPuzzle.Game.Gameplay.GameplayIdleMotion.ActorTrack;

namespace DramaPuzzle.Tests
{
    public sealed class GameplayIdleTests
    {
        [Test]
        public void ActorsUseIndependentFigmaPhasesAndLoop()
        {
            Assert.That(GameplayIdleMotion.SampleActor(Track.Alex, 0f, 0f, 0f).x, Is.EqualTo(8f));
            Assert.That(GameplayIdleMotion.SampleActor(Track.Bobo, 0f, 0f, 0f).x, Is.EqualTo(5.703f).Within(0.001f));
            Assert.That(GameplayIdleMotion.SampleActor(Track.Swing, 0f, 0f, 0f).x, Is.EqualTo(1.857f).Within(0.001f));
            Assert.That(GameplayIdleMotion.SampleActor(Track.Table, 0f, 0f, 0f).x, Is.EqualTo(7.236f).Within(0.001f));
            Assert.That(GameplayIdleMotion.SampleActor(Track.Bobo, 5.45f, 0f, 0f).x, Is.EqualTo(8f).Within(0.001f));
        }

        [Test]
        public void OpenNotesAndAdsUseTheirOwnTracks()
        {
            var alex = GameplayIdleMotion.SampleActor(Track.Alex, 0f, 2.64412f, 1f);
            var sophia = GameplayIdleMotion.SampleActor(Track.Swing, 0f, 0.64412f, 1f);
            Assert.That(GameplayIdleMotion.SampleActor(Track.Bobo, 0f, 0.64412f, 1f), Is.EqualTo(Vector2.zero));
            Assert.That(alex.x, Is.EqualTo(5f).Within(0.001f));
            Assert.That(alex.y, Is.EqualTo(-0.5f).Within(0.001f));
            Assert.That(sophia.x, Is.EqualTo(6f).Within(0.001f));
            Assert.That(sophia.y, Is.EqualTo(-0.6f).Within(0.001f));
            var sign = GameplayIdleMotion.SampleSign(3.78f);
            Assert.That(sign.x, Is.EqualTo(36f).Within(0.001f));
            Assert.That(sign.y, Is.EqualTo(13f).Within(0.001f));
            var label = GameplayIdleMotion.SampleAdsLabel(1.82f);
            Assert.That(label.x, Is.EqualTo(1.14f).Within(0.001f));
            Assert.That(label.y, Is.EqualTo(0.78f).Within(0.001f));
            Assert.That(label.z, Is.EqualTo(-5.5f).Within(0.001f));
            Assert.That(GameplayIdleMotion.SampleAdsScale(3.75f), Is.EqualTo(1.025f).Within(0.001f));
        }

        [Test]
        public void PausingFreezesTheSampleAndBlendsOnlyTheVisualChild()
        {
            var parent = new GameObject("Board");
            try
            {
                var actor = ActorView.Create(parent.transform, null);
                actor.Rect.anchoredPosition = new Vector2(75f, -24f);
                var visual = (RectTransform)actor.transform.Find("Visual");
                actor.ApplyIdle(new Vector2(8f, 0.5f), true, 1f);
                actor.ApplyIdle(new Vector2(2f, 0f), false, 0.5f);
                Assert.That(visual.anchoredPosition.y, Is.EqualTo(4f).Within(0.001f));
                actor.ApplyIdle(Vector2.one, false, 0.5f);
                Assert.That(visual.anchoredPosition, Is.EqualTo(Vector2.zero));
                Assert.That(visual.localRotation, Is.EqualTo(Quaternion.identity));
                Assert.That(actor.Rect.anchoredPosition, Is.EqualTo(new Vector2(75f, -24f)));
                actor.ApplyIdle(new Vector2(6f, 0f), true, 0.5f);
                Assert.That(visual.anchoredPosition.y, Is.EqualTo(3f).Within(0.001f));
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }
    }
}
