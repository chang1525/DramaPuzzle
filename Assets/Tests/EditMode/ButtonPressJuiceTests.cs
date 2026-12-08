using DramaPuzzle.Game.UI.Kit;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Tests
{
    /// <summary>Keyframe bấm nút = Figma 508:101 (nút) / 508:114 (lớp tối) — số lấy từ get_motion_context.</summary>
    public sealed class ButtonPressJuiceTests
    {
        static void AssertPose(float t, float sx, float sy, float lift, float dim)
        {
            var p = ButtonPressJuice.Evaluate(t);
            Assert.That(p.sx, Is.EqualTo(sx).Within(1e-4f), "scaleX @" + t);
            Assert.That(p.sy, Is.EqualTo(sy).Within(1e-4f), "scaleY @" + t);
            Assert.That(p.lift, Is.EqualTo(lift).Within(1e-4f), "lift @" + t);
            Assert.That(p.dim, Is.EqualTo(dim).Within(1e-4f), "dim @" + t);
        }

        [Test]
        public void KeyframesMatchFigmaTimeline()
        {
            AssertPose(0f, 1f, 1f, 0f, 0f);
            AssertPose(0.08f, 1.03f, 0.92f, 6f, 0.38f);     // nhấn xong
            AssertPose(0.14f, 1.03f, 0.92f, 6f, 0.38f);     // giữ
            AssertPose(0.28f, 0.96f, 1.08f, -10f, ButtonPressJuice.Evaluate(0.28f).dim);
            AssertPose(0.34f, ButtonPressJuice.Evaluate(0.34f).sx, ButtonPressJuice.Evaluate(0.34f).sy, ButtonPressJuice.Evaluate(0.34f).lift, 0f);
            AssertPose(0.40f, 1.015f, 0.985f, 2f, 0f);
            AssertPose(0.52f, 0.995f, 1.005f, -0.5f, 0f);
            AssertPose(0.62f, 1f, 1f, 0f, 0f);              // về đúng trạng thái gốc
            AssertPose(5f, 1f, 1f, 0f, 0f);
        }

        [Test]
        public void PressIsEasedOutAndReleaseStretchesPastRest()
        {
            // ease-out: giữa đoạn nhấn đã đi quá nửa đường tới tư thế nhấn
            Assert.That(ButtonPressJuice.Evaluate(0.04f).sy, Is.LessThan(0.96f));
            // thả: dọc đoạn 0.14→0.28 scaleY đi từ 0,92 lên 1,08 (vượt 1 = giãn)
            Assert.That(ButtonPressJuice.Evaluate(0.21f).sy, Is.GreaterThan(1f));
            Assert.That(ButtonPressJuice.Evaluate(0.28f).sx, Is.LessThan(1f));
        }

        [Test]
        public void ClickIsDeferredUntilPressAnimationHasPlayed()
        {
            var root = new GameObject("root", typeof(RectTransform), typeof(Canvas));
            try
            {
                int fired = 0;
                var box = Ui.Box("B", root.transform, 0, 0, 100, 50, Color.white, 10f);
                var btn = Ui.MakeButton(box.gameObject, () => fired++, false);
                btn.onClick.Invoke();                       // không có bấm thật → chạy ngay
                Assert.AreEqual(1, fired);

                var j = box.GetComponent<ButtonPressJuice>();
                j.OnPointerDown(new UnityEngine.EventSystems.PointerEventData(null) { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left });
                j.OnPointerUp(new UnityEngine.EventSystems.PointerEventData(null) { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left });
                btn.onClick.Invoke();
                btn.onClick.Invoke();                       // bấm đúp trong lúc chờ: bỏ qua
                Assert.AreEqual(1, fired, "chưa được chạy trước mốc ClickAt");

                var T = typeof(ButtonPressJuice);
                const System.Reflection.BindingFlags bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                T.GetField("t", bf).SetValue(j, ButtonPressJuice.ClickAt);
                T.GetField("skipFrame", bf).SetValue(j, false);
                T.GetMethod("Update", bf).Invoke(j, null);
                Assert.AreEqual(2, fired, "chạy đúng một lần khi tới ClickAt");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void MakeButtonAttachesJuiceUnlessOptedOutOrEmptyHit()
        {
            var root = new GameObject("root", typeof(RectTransform), typeof(Canvas));
            try
            {
                var shown = Ui.Box("Shown", root.transform, 0, 0, 100, 50, Color.white, 10f);
                Ui.MakeButton(shown.gameObject, () => { });
                Assert.That(shown.GetComponent<ButtonPressJuice>(), Is.Not.Null);

                var overlay = Ui.Rect("Overlay", root.transform, 0, 0, 100, 50);
                Ui.MakeButton(overlay.gameObject, () => { }, true, null, false);
                Assert.That(overlay.GetComponent<ButtonPressJuice>(), Is.Null);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
