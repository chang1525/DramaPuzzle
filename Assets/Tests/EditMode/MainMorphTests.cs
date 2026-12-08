using DramaPuzzle.Game.Flow;
using DramaPuzzle.Game.UI.Kit;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DramaPuzzle.Tests
{
    public sealed class MainMorphTests
    {
        GameObject canvas;
        MainScreen main;

        [SetUp]
        public void SetUp()
        {
            canvas = new GameObject("Main test", typeof(RectTransform), typeof(Canvas));
            var art = AssetDatabase.LoadAssetAtPath<FlowArt>("Assets/Art/UI/FlowArt.asset");
            Assert.That(art, Is.Not.Null);
            main = MainScreen.Build(canvas.transform, art, null);
            main.gameObject.SetActive(true);
            main.Refresh(Model(2, "Who stole the bride’s ring?"));
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(canvas);

        [Test]
        public void EpisodePillKeepsItsViewAsItExpands()
        {
            var pill = Bubble(3);
            Assert.That(pill.anchoredPosition.y, Is.EqualTo(-1104f).Within(0.01f));
            Assert.That(pill.sizeDelta.x, Is.EqualTo(293f).Within(0.01f));

            main.Transition(Model(3, "Who kissed her boyfriend at the birthday party?"));
            main.Pose(0.55f);

            Assert.That(Bubble(3), Is.SameAs(pill));
            Assert.That(pill.anchoredPosition.y, Is.EqualTo(-340f).Within(0.01f));
            Assert.That(pill.sizeDelta.x, Is.EqualTo(1000f).Within(0.01f));
        }

        [Test]
        public void RetargetInFlightKeepsCurrentPoseAndCommitsLatestEpisode()
        {
            var pill = Bubble(3);
            main.Transition(Model(3, "Who kissed her boyfriend at the birthday party?"));
            main.Pose(0.2f);
            var seen = pill.anchoredPosition;
            var size = pill.sizeDelta;

            main.Transition(Model(2, "Who stole the bride’s ring?"));
            main.Pose(0f);
            Assert.That(pill.anchoredPosition, Is.EqualTo(seen));
            Assert.That(pill.sizeDelta, Is.EqualTo(size));

            main.Pose(0.55f);
            Assert.That(main.IsBusy, Is.False);
            Assert.That(Bubble(3), Is.SameAs(pill));
            Assert.That(pill.anchoredPosition.y, Is.EqualTo(-1104f).Within(0.01f));
            Assert.That(Bubble(2).sizeDelta.x, Is.EqualTo(1000f).Within(0.01f));
        }

        [Test]
        public void EpisodeLabelKeepsItsPoseRelativeToTheTagDuringIdleWobble()
        {
            var episode = Bubble(2).parent;
            var rects = episode.GetComponentsInChildren<RectTransform>();
            var tag = System.Array.Find(rects, rt => rt.name == "Tag");
            var label = System.Array.Find(rects, rt => rt.name == "Label");
            main.IdlePose(0f);
            var startRotation = tag.rotation;
            var labelRotation = Quaternion.Inverse(tag.rotation) * label.rotation;
            var labelPosition = tag.InverseTransformPoint(label.position);

            main.IdlePose(1.38f);

            Assert.That(Quaternion.Angle(startRotation, tag.rotation), Is.EqualTo(7f).Within(0.02f));
            Assert.That(Quaternion.Angle(labelRotation, Quaternion.Inverse(tag.rotation) * label.rotation), Is.LessThan(0.02f));
            Assert.That(Vector3.Distance(labelPosition, tag.InverseTransformPoint(label.position)), Is.LessThan(0.01f));
        }

        RectTransform Bubble(int episode)
        {
            var rt = main.transform.Find($"Feed/Ep {episode:00}/Bubble") as RectTransform;
            Assert.That(rt, Is.Not.Null, $"Episode {episode} needs one shared Bubble view.");
            return rt;
        }

        static MainModel Model(int episode, string teaser)
        {
            var model = new MainModel { EpisodeNumber = episode, Teaser = teaser };
            for (int i = 1; i <= 3; i++)
                model.Pills.Add(new PillModel { EpisodeNumber = episode + i, Index = episode + i - 1, Unlocked = i < 3 });
            return model;
        }
    }
}
