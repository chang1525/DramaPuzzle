using System.IO;
using System.Linq;
using DramaPuzzle.Core.Json;
using DramaPuzzle.Core.Motion;
using DramaPuzzle.Game.Gameplay;
using DramaPuzzle.Game.Popups;
using DramaPuzzle.Game.UI.Kit;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DramaPuzzle.Tests
{
    /// <summary>Bộ phát motion đọc motion_spec.json (Figma page 233:2): easing, lấy mẫu, motion chung §8.4 và feel §8.5.</summary>
    public class MotionSpecTests
    {
        const string SpecPath = "Assets/Content/Motion/motion_spec.json";
        const double Px = 1.0, Deg = 0.5, Sc = 0.01;
        static MotionSpec spec;

        [OneTimeSetUp]
        public void Load()
        {
            spec = MotionSpec.Parse(File.ReadAllText(SpecPath));
            MotionLibrary.Init(AssetDatabase.LoadAssetAtPath<TextAsset>(SpecPath));
        }

        static double Tol(string field) => field.StartsWith("TRANSLATION") || field == "WIDTH" ? Px : field == "ROTATION" ? Deg : Sc;

        // ---------------- Easing
        [TestCase("L", 0.5, 0.5)]
        [TestCase("H", 0.99, 0.0)]
        [TestCase("H", 1.0, 1.0)]
        [TestCase("IO", 0.5, 0.5)]
        public void Easing_KnownPoints(string code, double k, double expected)
        {
            Assert.AreEqual(expected, MotionEasing.FromCode(code)(k), 1e-4);
        }

        [Test]
        public void Easing_BezierMatchesCssReference()
        {
            // So với Tween.Bezier đã dùng (đã đối chiếu CSS ở P4) tại nhiều điểm.
            var pairs = new (string code, System.Func<float, float> reference)[]
            {
                ("O", Tween.CssEaseOut), ("I", Tween.CssEaseIn), ("IO", Tween.CssEaseInOut), ("OB", Tween.Overshoot),
                ("C:0.45,0.05,0.55,0.95", Tween.Bezier(0.45f, 0.05f, 0.55f, 0.95f)),
            };
            foreach (var (code, reference) in pairs)
            {
                var e = MotionEasing.FromCode(code, out bool known);
                Assert.IsTrue(known, code);
                for (int i = 0; i <= 20; i++)
                {
                    double k = i / 20.0;
                    Assert.AreEqual(reference((float)k), e(k), 2e-3, $"{code} @ {k}");
                }
            }
        }

        [Test]
        public void Easing_OutBackOvershoots()
        {
            var e = MotionEasing.FromCode("OB");
            Assert.Greater(Enumerable.Range(1, 99).Max(i => e(i / 100.0)), 1.05);
            Assert.AreEqual(1.0, e(1.0), 1e-9);
        }

        // ---------------- Spec
        [Test]
        public void Spec_LoadsAllFramesWithKnownEasings()
        {
            Assert.AreEqual(43, spec.Frames.Count());
            Assert.AreEqual(0, spec.UnknownEasings, "Có mã easing chưa quy đổi");
            Assert.AreEqual(869, spec.Frames.Sum(f => f.Layers.Count)); // 921 − 12 tim, 34 pháo cũ Feel 01 − 6 tim Feel 03 (08/12/2026)
        }

        /// <summary>Lấy mẫu mọi keyframe của mọi track: phải trả đúng value của keyframe (keyframe trùng giờ: cái sau cùng).</summary>
        [Test]
        public void Spec_SamplesEveryKeyframeExactly()
        {
            var root = JsonReader.Parse(File.ReadAllText(SpecPath));
            int checkedKf = 0;
            foreach (var fn in root.Get("frames").Items)
            {
                var frame = spec.Frame(fn.Get("id").AsString);
                foreach (var ln in fn.Get("layers").Items)
                {
                    var layer = frame.Layer(ln.Get("id").AsString);
                    foreach (var kv in ln.Get("tracks").Members)
                    {
                        var track = layer.Track(kv.Key);
                        if (track == null) continue; // fill/visibility…
                        var kfs = kv.Value.Items;
                        for (int i = 0; i < kfs.Count; i++)
                        {
                            double t = kfs[i].Items[0].AsNumber;
                            if (i + 1 < kfs.Count && kfs[i + 1].Items[0].AsNumber <= t + 1e-9) continue;
                            Assert.AreEqual(kfs[i].Items[1].AsNumber, track.Sample(t), Tol(kv.Key), $"{frame.Id}/{layer.Id}/{kv.Key} @ {t}");
                            checkedKf++;
                        }
                    }
                }
            }
            Assert.Greater(checkedKf, 12000);
        }

        [Test]
        public void Spec_SamplesBetweenKeyframesWithArrivingEasing()
        {
            // Feel 01 Alex TRANSLATION_Y: 0 @0.88 → −42 @1.06 (O); giữa đoạn = −42·EaseOut(0.5).
            var y = spec.Track("612:6", "612:18", "TRANSLATION_Y");
            Assert.AreEqual(-42.0 * MotionEasing.EaseOut(0.5), y.Sample(0.97), Px);
            Assert.AreEqual(-42.0, y.Sample(1.06), Px);
            Assert.AreEqual(0.0, y.Sample(4.0), Px);
            // trước kf đầu giữ giá trị đầu
            Assert.AreEqual(572.0, y.Sample(-1), Px);
            // HOLD: Card - Julia OPACITY 1 → 0 @0.4 (H)
            var card = spec.Track("612:6", "612:309", "OPACITY");
            Assert.AreEqual(1.0, card.Sample(0.39), Sc);
            Assert.AreEqual(0.0, card.Sample(0.4), Sc);
        }

        [Test]
        public void Track_ReplaceStartValueKeepsCurve()
        {
            var x = spec.Track("612:6", "612:18", "TRANSLATION_X").WithValueReplaced(-84, -200);
            Assert.AreEqual(-200.0, x.Sample(0.4), Px);
            Assert.AreEqual(18.0, x.Sample(0.75), Px);
            Assert.AreEqual(0.0, x.Sample(0.83), Px);
        }

        // ---------------- Motion chung §8.4
        [TestCase(0f, 0.6f)]
        [TestCase(0.24f, 1.06f)]
        [TestCase(0.38f, 0.98f)]
        [TestCase(0.5f, 1f)]
        public void Popup_ContentScaleFollowsSeriesSpec(float t, float expected) => Assert.AreEqual(expected, PopupBase.ContentScaleAt(t), Sc);

        [Test]
        public void Popup_HeaderAndDimFollowSpec()
        {
            Assert.AreEqual(0.4f, PopupBase.HeaderScaleAt(0.15f), Sc);   // giữ 0.16 s
            Assert.AreEqual(1.12f, PopupBase.HeaderScaleAt(0.34f), Sc);
            Assert.AreEqual(1f, PopupBase.HeaderScaleAt(0.48f), Sc);
            Assert.AreEqual(0.75f, PopupBase.DimAlphaAt(0.2f), Sc);
            Assert.AreEqual(1f, PopupBase.ContentAlphaAt(0.1f), Sc);
        }

        [Test]
        public void IdlePulse_PrimaryRewardAndPeriod()
        {
            Assert.AreEqual(1f, IdlePulse.Evaluate(0f, IdlePulse.Primary), Sc);
            Assert.AreEqual(1.03f, IdlePulse.Evaluate(0.65f, IdlePulse.Primary), Sc);
            Assert.AreEqual(1f, IdlePulse.Evaluate(1.3f, IdlePulse.Primary), Sc);
            Assert.AreEqual(1.04f, IdlePulse.Evaluate(0.65f, IdlePulse.Strong), Sc);
            Assert.AreEqual(1.07f, IdlePulse.Evaluate(0.65f + 1.3f * 3, IdlePulse.Reward), Sc); // lặp
        }

        // ---------------- Feel §8.5
        [Test]
        public void Feel_CorrectHasSnapSquashHoldBounce42()
        {
            var l = spec.Layer(PlacementFeel.CorrectFrame, PlacementFeel.CorrectActor);
            var landed = PlacementFeel.SampleActor(l, 0.83f, -300, 400, 1.08f, -84, 572);
            Assert.AreEqual(0f, landed.x, Px); Assert.AreEqual(0f, landed.y, Px);
            Assert.AreEqual(1.14f, landed.sx, Sc); Assert.AreEqual(0.88f, landed.sy, Sc); // squash
            var hold = PlacementFeel.SampleActor(l, 0.88f, -300, 400, 1.08f, -84, 572);
            Assert.AreEqual(landed.sx, hold.sx, Sc);                                     // đứng hình 0.05 s
            Assert.AreEqual(-42f, PlacementFeel.SampleActor(l, 1.06f, -300, 400, 1.08f, -84, 572).y, Px); // nảy 42 px
            var start = PlacementFeel.SampleActor(l, 0.4f, -300, 400, 1.08f, -84, 572);
            Assert.AreEqual(-300f, start.x, Px); Assert.AreEqual(400f, start.y, Px); Assert.AreEqual(1.08f, start.sx, Sc);
            var end = PlacementFeel.SampleActor(l, 1.46f, -300, 400, 1.08f, -84, 572);
            Assert.AreEqual(1f, end.sx, Sc); Assert.AreEqual(1f, end.sy, Sc); Assert.AreEqual(0f, end.y, Px);
            Assert.AreEqual(0, spec.Frame(PlacementFeel.CorrectFrame).Named("FX - Heart").Count(), "§8.5.1: không tim");
            Assert.AreEqual(9, spec.Frame(PlacementFeel.CorrectFrame).Named("FX - Twinkle v2").Count());
            var tw = spec.Layer(PlacementFeel.CorrectFrame, PlacementFeel.CorrectTwinkles[0]);
            Assert.AreEqual(1.0, tw.Sample("OPACITY", 1.5, 0), Sc);      // sáng 1.05 → 2.05
            Assert.AreEqual(0.0, tw.Sample("OPACITY", 2.06, 0), Sc);
            Assert.AreEqual(1.15, tw.Sample("SCALE_XY", 1.27, 0), Sc);   // pop 1.15 ở +0.22
            Assert.AreEqual(0.6, tw.Sample("SCALE_XY", 1.5, 0), Sc);
            Assert.AreEqual(70.0, tw.Sample("ROTATION", 2.05, 0), Deg);
            Assert.AreEqual(3, PlacementFeel.ComboTwinkles.Length);
            Assert.AreEqual(3, PlacementFeel.CorrectTwinkles.Length);
            Assert.LessOrEqual(PlacementFeel.CorrectLand - PlacementFeel.CorrectStart, 1f, "khoá kéo thả ≤ ~1 s");
        }

        [Test]
        public void Feel_SnapIsInstant()
        {
            Assert.LessOrEqual(PlacementFeel.SnapSeconds, 0.12f);
            var l = spec.Layer(PlacementFeel.CorrectFrame, PlacementFeel.CorrectActor);
            var p0 = PlacementFeel.SnapPose(l, 0f, PlacementFeel.CorrectSnapEnd, PlacementFeel.CorrectSnapLand, -300, 400, 1.08f, -84, 572);
            Assert.AreEqual(-300f, p0.x, Px); Assert.AreEqual(400f, p0.y, Px); Assert.AreEqual(1.08f, p0.sx, Sc);
            // ease-out mạnh: nửa thời gian hút đã đi ≥ 85% quãng đường
            var half = PlacementFeel.SnapPose(l, PlacementFeel.SnapSeconds * 0.5f, PlacementFeel.CorrectSnapEnd, PlacementFeel.CorrectSnapLand, -300, 400, 1.08f, -84, 572);
            Assert.LessOrEqual(Mathf.Abs(half.x), 300f * 0.15f);
            // chạm slot + squash Figma chỉ sau ~0.18 s từ lúc thả
            float land = PlacementFeel.GameTime(PlacementFeel.CorrectSnapLand, PlacementFeel.CorrectSnapEnd);
            Assert.LessOrEqual(land, 0.2f);
            var at = PlacementFeel.SnapPose(l, land, PlacementFeel.CorrectSnapEnd, PlacementFeel.CorrectSnapLand, -300, 400, 1.08f, -84, 572);
            Assert.AreEqual(0f, at.x, Px); Assert.AreEqual(1.14f, at.sx, Sc); Assert.AreEqual(0.88f, at.sy, Sc);
            // không vượt đích sau pha hút
            var mid = PlacementFeel.SnapPose(l, PlacementFeel.SnapSeconds + 0.02f, PlacementFeel.CorrectSnapEnd, PlacementFeel.CorrectSnapLand, -300, 400, 1.08f, -84, 572);
            Assert.AreEqual(0f, mid.x, Px); Assert.AreEqual(0f, mid.y, Px);
            // đặt sai: rung bắt đầu ≤ 0.2 s sau khi thả
            Assert.LessOrEqual(PlacementFeel.GameTime(0.89f, PlacementFeel.WrongSnapEnd), 0.25f);
        }

        [Test]
        public void Feel_WrongShake8BeatsDecaying()
        {
            var l = spec.Layer(PlacementFeel.WrongFrame, PlacementFeel.WrongActor);
            var x = l.Track("TRANSLATION_X");
            float[] beats = { 0.89f, 0.95f, 1.01f, 1.07f, 1.13f, 1.19f, 1.25f, 1.31f };
            double prev = double.MaxValue;
            for (int i = 0; i < beats.Length - 1; i++)
            {
                double amp = System.Math.Abs(x.Sample(beats[i]));
                Assert.Less(amp, prev + 1e-6); prev = amp;
            }
            Assert.AreEqual(22.0, x.Sample(0.89), Px);
            Assert.AreEqual(3.0, System.Math.Abs(l.Track("ROTATION").Sample(0.89)), Deg);
            // mặt zoom 1 → 1.2 → 0.96 → 1, hiện 0.87 → tắt ~1.47
            Assert.AreEqual(1.2f, l.Track("SCALE_X").Sample(0.96), Sc);
            Assert.AreEqual(0.96f, l.Track("SCALE_X").Sample(1.09), Sc);
            var face = spec.Track(PlacementFeel.WrongFrame, PlacementFeel.WrongFace, "OPACITY");
            Assert.AreEqual(1.0, face.Sample(0.9), Sc); Assert.AreEqual(0.0, face.Sample(1.5), Sc);
            // về tray: cuối track về đúng vị trí khay thật
            var back = PlacementFeel.SampleActor(l, PlacementFeel.WrongEnd, 250, -600, 0.8f, -521, 987);
            Assert.AreEqual(250f, back.x, Px); Assert.AreEqual(-600f, back.y, Px); Assert.AreEqual(0.8f, back.sx, Sc);
        }

        [Test]
        public void Feel_SadFaceAnchoredToNameplate()
        {
            // Mẫu GDD §8.5.2: ô tên 138 px → mặt rộng ~104, tâm cách mép trên ô tên ~101 px.
            var f = PlacementFeel.FacePlacement(new Vector3(5f, -80f, 138f));
            Assert.AreEqual(5f, f.x, 0.01f);
            Assert.AreEqual(-80f + 101.4f, f.y, 1f);
            Assert.AreEqual(103.5f, f.z, 1f);
        }

        [Test]
        public void Feel_FinalCameraZoomBouncesAndConfetti()
        {
            var cam = spec.Layer(PlacementFeel.FinalFrame, PlacementFeel.FinalCamera);
            Assert.AreEqual(1.06, cam.Sample("SCALE_XY", 1.0, 0), Sc);
            Assert.AreEqual(1.0, cam.Sample("SCALE_XY", 2.2, 0), Sc);
            var a = spec.Layer(PlacementFeel.FinalFrame, PlacementFeel.FinalActor);
            Assert.AreEqual(-62.0, a.Sample("TRANSLATION_Y", 1.05, 0), Px);
            Assert.AreEqual(-24.0, a.Sample("TRANSLATION_Y", 1.35, 0), Px);
            Assert.AreEqual(160, spec.Frame(PlacementFeel.FinalFrame).Named("FX - Confetti").Count());
            Assert.AreEqual(0, spec.Frame(PlacementFeel.FinalFrame).Named("FX - Heart").Count(), "§8.5.3: không tim");
            Assert.AreEqual(10, PlacementFeel.ConfettiHex.Length);
        }
    }
}
