using System;
using System.Collections;
using System.Collections.Generic;
using DramaPuzzle.Game.Audio;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Flow
{
    /// <summary>
    /// "Dán lên bảng" (GDD bảng Dán lên bảng, Figma `537:375` 1 ảnh / `598:2` nhiều ảnh): ảnh level vừa qua bật ra giữa màn,
    /// flash, caption, rồi bay vòng cung vào tab Shame và hiện badge NEW. 1 ảnh: bật ra rồi chờ chạm bất kỳ đâu mới bay. Từ 2 ảnh: chồng thẻ (lộ tối đa 3),
    /// chạm 1 lần → các thẻ lần lượt bay (cách 0.35 s). Mỗi thẻ dán xong gọi onPasted (lưu ngay, tắt app giữa chừng vẫn đúng).
    /// </summary>
    public sealed class ShamePasteOverlay : MonoBehaviour
    {
        const string F = "537:375";
        const float CardW = 608f, CardH = 752f, CardCx = 540f, CardCy = 1016f;
        const float FlyStart = 1.55f, FlyEnd = 2.1f, Spacing = 0.35f;
        /// <summary>1 ảnh: dừng ở mốc caption còn hiện đủ, thẻ nghỉ −3° (537:489 mờ dần từ 1.4 s) để chờ chạm.</summary>
        const float HoldAt = 1.4f;

        FlowArt art;
        CanvasGroup group;
        Image scrim, flash;
        TextMeshProUGUI caption;
        RectTransform cardLayer;
        NavBar nav;
        public bool IsRunning { get; private set; }
        internal event Action<int> Tapped;

        public static ShamePasteOverlay Build(Transform parent, FlowArt art, NavBar nav)
        {
            var root = Ui.Stretch("Overlay - Paste to Hall of Shame", parent);
            var o = root.gameObject.AddComponent<ShamePasteOverlay>();
            o.art = art; o.nav = nav;
            o.group = root.gameObject.AddComponent<CanvasGroup>();
            o.scrim = Ui.Stretch("Scrim", root).gameObject.AddComponent<Image>();
            o.scrim.color = Palette.WithAlpha(Palette.Overlay, 0f);
            o.cardLayer = Ui.Stretch("Cards", root);
            o.caption = Ui.Text("Caption", root, "ADDED TO HALL OF SHAME!", 540f, 1440f, 1060f, TextStyles.Bold, 64f, Palette.White, 6f, 1.2f, center: true);
            o.caption.textWrappingMode = TextWrappingModes.NoWrap;
            Tween.CenterPivot(o.caption.rectTransform);
            o.flash = Ui.Stretch("Camera Flash", root).gameObject.AddComponent<Image>();
            o.flash.color = new Color(1f, 1f, 1f, 0f); o.flash.raycastTarget = false;
            root.gameObject.SetActive(false);
            return o;
        }

        /// <summary>Chạy hàng chờ (đã theo thứ tự level). <paramref name="onPasted"/> mỗi thẻ chạm tab; <paramref name="done"/> khi đóng.</summary>
        public void Play(List<ShameItem> queue, Action<string> onPasted, Action done)
        {
            if (queue == null || queue.Count == 0) { done?.Invoke(); return; }
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            StopAllCoroutines();
            IsRunning = true;
            StartCoroutine(queue.Count == 1 ? Single(queue[0], onPasted, done) : Stack(queue, onPasted, done));
        }

        RectTransform Card(ShameItem it, float rot)
        {
            var card = Ui.CenterRect("Polaroid · " + it.Label, cardLayer, CardCx, CardCy, CardW, CardH + 32f, rot);
            Ui.Box("Card", card, 0f, 32f, CardW, CardH, Palette.White, 24f, 6f, 10f, 0.2f);
            var photo = Ui.Rect("Photo", card, 35.2f, 67.2f, 537.6f, 528f);
            Ui.Box("Fill", photo, 0f, 0f, 537.6f, 528f, it.Innocent ? HallOfShameScreen.InnocentPhoto : HallOfShameScreen.GuiltyPhoto, 10f);
            HallOfShameScreen.Portrait(photo, it, 537.6f, 528f);
            Ui.Box("Photo Border", photo, 0f, 0f, 537.6f, 528f, new Color(1f, 1f, 1f, 0f), 10f, 5f);
            Ui.Text("Name", card, string.IsNullOrEmpty(it.Name) ? it.Label : it.Name, CardW / 2f, 630f, CardW - 20f, TextStyles.Bold, 72f, Palette.Ink, 0f, 1.2f, center: true)
                .textWrappingMode = TextWrappingModes.NoWrap;
            Ui.ImgCentered("Pin", card, CardW / 2f, 32f, art.shamePin, 64f, 64f);
            return card;
        }

        IEnumerator Single(ShameItem it, Action<string> onPasted, Action done)
        {
            var card = Card(it, 0f);
            var cg = card.gameObject.AddComponent<CanvasGroup>();
            var target = ShameTarget();
            bool pasted = false;
            Action<float> pose = t =>
            {
                scrim.color = Palette.WithAlpha(Palette.Overlay, MotionLibrary.Track(F, "590:360", "OPACITY").S(t, 0f));
                flash.color = new Color(1f, 1f, 1f, MotionLibrary.Track(F, "590:361", "OPACITY").S(t, 0f));
                caption.alpha = MotionLibrary.Track(F, "537:489", "OPACITY").S(t, 0f);
                float cs = MotionLibrary.Track(F, "537:489", "SCALE_XY").S(t, 1f);
                caption.rectTransform.localScale = new Vector3(cs, cs, 1f);
                PoseCard(card, cg, t, target);
                if (!pasted && t >= FlyEnd) { pasted = true; GameAudio.PhotoPinned(0); onPasted?.Invoke(it.LevelId); nav?.AnimateShameBadge(); }
            };
            // bật ra + flash + caption, rồi đứng chờ: chạm bất kỳ đâu thẻ mới bay vào tab Shame
            GameAudio.PhotoPopped();
            yield return MotionLibrary.Play(0f, HoldAt, pose);
            yield return WaitTap(1);
            yield return MotionLibrary.Play(HoldAt, 2.6f, pose);
            if (!pasted) { onPasted?.Invoke(it.LevelId); nav?.AnimateShameBadge(); }
            Finish(done);
        }

        /// <summary>Pose polaroid theo 537:488; điểm đến tính theo vị trí thật của tab Shame (Figma −432, +1233 so với tâm thẻ).</summary>
        static void PoseCard(RectTransform card, CanvasGroup cg, float t, Vector2 target)
        {
            if (card == null) return;
            cg.alpha = MotionLibrary.Track(F, "537:488", "OPACITY").S(t, 0f);
            float s = MotionLibrary.Track(F, "537:488", "SCALE_XY").S(t, 1f);
            card.localScale = new Vector3(s, s, 1f);
            card.localRotation = Quaternion.Euler(0f, 0f, -MotionLibrary.Track(F, "537:488", "ROTATION").S(t, 0f));
            float fx = MotionLibrary.Track(F, "537:488", "TRANSLATION_X").S(t, 0f) / -432f;
            float fy = MotionLibrary.Track(F, "537:488", "TRANSLATION_Y").S(t, 0f) / 1233f;
            card.anchoredPosition = new Vector2(CardCx + (target.x - CardCx) * fx, -(CardCy + (target.y - CardCy) * fy));
        }

        Vector2 ShameTarget()
        {
            if (nav == null) return new Vector2(108f, 2249f);
            var icon = nav.ShameIcon;
            var parent = (RectTransform)transform;
            var local = parent.InverseTransformPoint(icon.TransformPoint(icon.rect.center));
            var r = parent.rect;
            return new Vector2(local.x - r.xMin, r.yMax - local.y);
        }

        IEnumerator Stack(List<ShameItem> queue, Action<string> onPasted, Action done)
        {
            // thẻ level sớm nhất nằm trên cùng; lộ tối đa 3 thẻ lệch góc; không có số đếm
            float[] tilt = { -3f, 7f, -9f };
            var cards = new List<(RectTransform rt, CanvasGroup cg, ShameItem it)>();
            for (int i = queue.Count - 1; i >= 0; i--)
            {
                var c = Card(queue[i], i < 3 ? tilt[i] : 0f);
                var cg = c.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = 0f;
                cards.Insert(0, (c, cg, queue[i]));
            }
            // mở: nền mờ + thẻ bật ra (0 → 0.52 s theo 537:488)
            GameAudio.PhotoPopped();
            yield return MotionLibrary.Play(0f, 0.9f, t =>
            {
                scrim.color = Palette.WithAlpha(Palette.Overlay, MotionLibrary.Track(F, "590:360", "OPACITY").S(t, 0f));
                caption.alpha = MotionLibrary.Track(F, "537:489", "OPACITY").S(t, 0f);
                float cs = MotionLibrary.Track(F, "537:489", "SCALE_XY").S(t, 1f);
                caption.rectTransform.localScale = new Vector3(cs, cs, 1f);
                for (int i = 0; i < cards.Count; i++)
                {
                    var (rt, cg, _) = cards[i];
                    cg.alpha = i < 3 ? MotionLibrary.Track(F, "537:488", "OPACITY").S(t - i * 0.08f, 0f) : 0f;
                    float s = MotionLibrary.Track(F, "537:488", "SCALE_XY").S(t - i * 0.08f, 1f);
                    rt.localScale = new Vector3(s, s, 1f);
                }
            });
            caption.text = "TAP TO PIN!";
            yield return WaitTap(queue.Count);
            caption.alpha = 0f;
            caption.text = "ADDED TO HALL OF SHAME!";

            var target = ShameTarget();
            for (int i = 0; i < cards.Count; i++) StartCoroutine(FlyOne(cards, i, i * Spacing, target, onPasted));
            yield return new WaitForSecondsRealtime((cards.Count - 1) * Spacing + (FlyEnd - FlyStart) + 0.1f);
            yield return Tween.Run(0.45f, k => scrim.color = Palette.WithAlpha(Palette.Overlay, 0.6f * (1f - k)), t => t);
            Finish(done);
        }

        IEnumerator FlyOne(List<(RectTransform rt, CanvasGroup cg, ShameItem it)> cards, int i, float delay, Vector2 target, Action<string> onPasted)
        {
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            var (rt, cg, it) = cards[i];
            if (rt == null) yield break;
            // thẻ sau trồi lên chỗ trên cùng trước khi bay
            cg.alpha = 1f;
            float r0 = -rt.localEulerAngles.z;
            yield return Tween.Run(0.12f, k => { if (rt != null) rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpAngle(-r0, 3f, k)); });
            yield return MotionLibrary.Play(FlyStart, FlyEnd + 0.04f, t => PoseCard(rt, cg, t, target));
            GameAudio.PhotoPinned(i);
            onPasted?.Invoke(it.LevelId);
            nav?.AnimateShameBadge();
            if (rt != null) Destroy(rt.gameObject);
        }

        /// <summary>Chờ một lần chạm ở bất kỳ đâu trên màn (lớp hứng chạm phủ toàn overlay, trên cùng).</summary>
        IEnumerator WaitTap(int count)
        {
            bool tapped = false;
            var hit = Ui.Stretch("Tap Catcher", transform);
            hit.SetAsLastSibling();
            Ui.MakeButton(hit.gameObject, () => tapped = true, false, null, juice: false);
            while (!tapped) yield return null;
            Tapped?.Invoke(count);
            Destroy(hit.gameObject);
        }

        void Finish(Action done)
        {
            for (int i = cardLayer.childCount - 1; i >= 0; i--) Destroy(cardLayer.GetChild(i).gameObject);
            scrim.color = Palette.WithAlpha(Palette.Overlay, 0f);
            flash.color = new Color(1f, 1f, 1f, 0f);
            caption.alpha = 0f;
            IsRunning = false;
            gameObject.SetActive(false);
            done?.Invoke();
        }
    }
}
