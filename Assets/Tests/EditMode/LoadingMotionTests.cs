using DramaPuzzle.Game.Flow;
using DramaPuzzle.Game.UI.Kit;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Tests
{
    public sealed class LoadingMotionTests
    {
        GameObject canvas;
        LoadingScreen loading;

        [SetUp]
        public void SetUp()
        {
            canvas = new GameObject("Loading test", typeof(RectTransform), typeof(Canvas));
            var art = AssetDatabase.LoadAssetAtPath<FlowArt>("Assets/Art/UI/FlowArt.asset");
            Assert.That(art, Is.Not.Null);
            loading = LoadingScreen.Build(canvas.transform, art);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(canvas);

        [TestCase(0f)]
        [TestCase(0.125f)]
        [TestCase(0.5f)]
        [TestCase(0.97f)]
        [TestCase(1f)]
        public void SweepLineAndFillStayAttachedToTheKnob(float progress)
        {
            loading.SetProgress(progress);
            var head = RectAt("Loading Sweep/Bar - Knob");
            var line = RectAt("Loading Sweep/FX - Reveal Line");
            var fill = RectAt("Bar - Fill (Snake Skin)");
            var girl = RectAt("Girl Reveal");
            var snake = RectAt("Snake Reveal");
            var headCenter = head.TransformPoint(head.rect.center);
            var lineEnd = line.TransformPoint(new Vector2(line.rect.center.x, line.rect.yMin));

            Assert.That(Vector3.Distance(lineEnd, headCenter), Is.LessThan(0.01f));
            Assert.That(fill.TransformPoint(new Vector2(fill.rect.xMax, 0)).x, Is.EqualTo(headCenter.x).Within(0.01f));
            Assert.That(girl.TransformPoint(new Vector2(girl.rect.xMin, 0)).x, Is.EqualTo(headCenter.x).Within(0.01f));
            Assert.That(snake.TransformPoint(new Vector2(snake.rect.xMax, 0)).x, Is.EqualTo(headCenter.x).Within(0.01f));
            Assert.That(fill.GetComponent<RoundedBox>().enabled, Is.EqualTo(progress > 0f));
            Assert.That(girl.gameObject.activeSelf, Is.EqualTo(progress < 1f));
        }

        [Test]
        public void BothEyesCloseWhileTheArtworkIsSplit()
        {
            var girl = RectAt("Girl Reveal/Girl Art/Art - Girl Blink Closed").GetComponent<Image>();
            var snake = RectAt("Snake Reveal/Art - Snake Blink Closed").GetComponent<Image>();
            loading.Pose(2.59f);
            Assert.That(loading.Progress, Is.InRange(0.45f, 0.6f));
            Assert.That(girl.color.a, Is.EqualTo(1f));
            Assert.That(snake.color.a, Is.EqualTo(1f));

            loading.Pose(6.35f);
            Assert.That(loading.Progress, Is.EqualTo(1f));
            Assert.That(snake.color.a, Is.EqualTo(1f));
            Assert.That(LoadingScreen.TotalSeconds, Is.GreaterThan(6.42f));
        }

        [Test]
        public void LoadingDotsStepWithoutRelayoutAndPuzzleFinishesItsBounce()
        {
            var label = RectAt("Text - Loading").GetComponent<TextMeshProUGUI>();
            var puzzle = RectAt("Title - PUZZLE");
            var shadow = RectAt("Title - PUZZLE Extrude");
            var drama = RectAt("Title - DRAMA");
            var labelPosition = label.rectTransform.anchoredPosition;

            for (int dots = 0; dots <= 3; dots++)
            {
                loading.Pose(dots * 0.3f);
                Assert.That(label.text, Is.EqualTo("Loading" + new string('.', dots)));
                Assert.That(label.rectTransform.anchoredPosition, Is.EqualTo(labelPosition));
            }
            loading.Pose(1.26f);
            Assert.That(label.text, Is.EqualTo("Loading"));

            loading.Pose(4.8f);
            Assert.That(puzzle.localScale.x, Is.EqualTo(1.12f).Within(0.001f));
            Assert.That(shadow.localScale, Is.EqualTo(puzzle.localScale));
            Assert.That(drama.localScale, Is.EqualTo(Vector3.one));
            loading.Pose(LoadingScreen.TotalSeconds);
            Assert.That(puzzle.localScale, Is.EqualTo(Vector3.one));
        }

        RectTransform RectAt(string path)
        {
            var rect = loading.transform.Find(path) as RectTransform;
            Assert.That(rect, Is.Not.Null, path);
            return rect;
        }
    }
}
