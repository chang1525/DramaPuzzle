using System;
using System.Collections;
using DramaPuzzle.Core.Levels;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Flow
{
    /// <summary>
    /// Level Intro (Figma 404:2): phủ lên màn Gameplay đã dựng sẵn — lớp tối 75% + tia sáng, đầu cô gái + rắn,
    /// bảng "EPISODE nn" hồng nghiêng và huy hiệu độ khó. Tự đóng sau ~2,3s hoặc chạm để bỏ qua.
    /// Motion tối thiểu (pop/trượt/fade); keyframe chi tiết để P4.
    /// </summary>
    public sealed class LevelIntroScreen : ScreenBase
    {
        // Tia sáng: 2 lớp Figma 404:751 (vàng) + 404:753 (hồng), 2327×2327, tâm (540, 1173), alpha mờ dần theo bán kính.
        const float RaysSize = 2327.35f, RaysCx = 540f, RaysCy = 1173.5f;
        RectTransform rays, raysPink, girl, snake, plate, plateTag, plateLabel, badge;
        Image dim;
        CanvasGroup girlGroup, snakeGroup, badgeGroup;
        Image girlBlink, snakeBlink;
        Image[] tongues;
        TextMeshProUGUI plateText, badgeText;
        RoundedBox badgeBox;
        Action onDone, onBackdropHandoff;
        bool finished;

        public static LevelIntroScreen Build(Transform parent, FlowArt art)
        {
            var s = Create<LevelIntroScreen>("Screen - Level Intro", parent);
            s.CreateUi(art);
            return s;
        }

        void CreateUi(FlowArt art)
        {
            var root = (RectTransform)transform;
            dim = Ui.Stretch("Overlay - Dim", root).gameObject.AddComponent<Image>();
            dim.color = Palette.WithAlpha(Palette.Overlay, 0.75f);
            dim.raycastTarget = true;
            Ui.MakeButton(dim.gameObject, Skip, true, null, false);

            rays = Ui.ImgCentered("FX - Intro Rays", root, RaysCx, RaysCy, art.introRaysYellow != null ? art.introRaysYellow : art.introRays, RaysSize, RaysSize).rectTransform;
            raysPink = Ui.ImgCentered("FX - Intro Rays Pink", root, RaysCx, RaysCy, art.introRaysPink, RaysSize, RaysSize).rectTransform;
            raysPink.gameObject.SetActive(art.introRaysPink != null);

            girl = Ui.CenterRect("Head - Girl", root, 540f, 1100f, 640, 640);
            Ui.Img("Art", girl, 0, 0, art.introGirl).rectTransform.sizeDelta = new Vector2(640, 640);
            girlBlink = Ui.Img("Head - Girl Blink", girl, 0, 0, art.introGirlBlink, 640, 640);
            girlBlink.color = new Color(1, 1, 1, 0);
            girlGroup = girl.gameObject.AddComponent<CanvasGroup>();
            snake = Ui.CenterRect("Head - Snake", root, 540f, 1126f, 576, 576);
            Ui.Img("Art", snake, 0, 0, art.introSnake).rectTransform.sizeDelta = new Vector2(576, 576);
            snakeBlink = Ui.Img("Head - Snake Blink", snake, 0, 0, art.introSnakeBlink, 576, 576);
            snakeBlink.color = new Color(1, 1, 1, 0);
            tongues = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                tongues[i] = Ui.Img("Head - Snake Tongue " + (i + 1), snake, 0, 0, art.introTongues[i], 576, 576);
                tongues[i].color = new Color(1, 1, 1, 0);
            }

            snakeGroup = snake.gameObject.AddComponent<CanvasGroup>();
            // Nameplate: hộp hồng 605×156 xoay +5,2° (CSS) = -5,2° Unity, tâm (517, 1462)
            plate = Ui.CenterRect("Nameplate", root, 517f, 1462f, 605.2f, 155.6f, -5.2f);
            plateTag = Tween.CenterPivot(Ui.Box("Tag", plate, 0, 0, 605.2f, 155.6f, Palette.Pink, 52f, 7f).rectTransform);
            plateText = Ui.Text("Text", plate, "EPISODE 01", 302.6f, 29f, 560, TextStyles.Bold, 90, Palette.White, 7.7f, 1.05f, center: true);
            plateText.textWrappingMode = TextWrappingModes.NoWrap;
            plateLabel = Tween.CenterPivot(plateText.rectTransform);

            // Badge độ khó: 290×112 xoay -3,33° CSS → +3,33 Unity, tâm (766, 1353)
            badge = Ui.CenterRect("Badge - Difficulty", root, 766f, 1353.4f, 290f, 112f, 3.33f);
            badgeGroup = badge.gameObject.AddComponent<CanvasGroup>();
            badgeBox = Ui.Box("Background", badge, 0, 0, 290, 112, Palette.Hex(0xFF9A3C), 34f, 7f);
            badgeText = Ui.Text("Label", badge, "MEDIUM", 145f, 22f, 280, TextStyles.Bold, 58, Palette.White, 4.7f, 0.92f, center: true);
            badgeText.textWrappingMode = TextWrappingModes.NoWrap;
        }

        public void Play(int episode, Difficulty difficulty, Action done, Action backdropHandoff = null)
        {
            onDone = done;
            onBackdropHandoff = backdropHandoff;
            finished = false;
            dim.enabled = true;
            plateText.text = $"EPISODE {episode:00}";
            switch (difficulty)
            {
                case Difficulty.Medium: badgeBox.Fill = Palette.Hex(0xFF9A3C); badgeText.text = "MEDIUM"; break;
                case Difficulty.Hard: badgeBox.Fill = Palette.Hex(0xF2545B); badgeText.text = "HARD"; break;
                case Difficulty.SuperHard: badgeBox.Fill = Palette.Hex(0x7B4DD6); badgeText.text = "SUPER HARD"; badgeText.fontSize = 46; break;
                default: badgeBox.Fill = Palette.SkySoft; badgeText.text = "NORMAL"; break;
            }
            Show(0.2f);
            DramaPuzzle.Game.Audio.AudioManager.Play(DramaPuzzle.Game.Audio.Sfx.IntroStinger);
            DramaPuzzle.Game.Audio.AudioManager.Play(DramaPuzzle.Game.Audio.Sfx.Whoosh);
            StartCoroutine(Sequence());
        }

        // Keyframe đọc từ Figma (get_motion_context, vòng 2,5s): tia sáng xoay 25° → -10° + scale 0,4 → 1 (0,35s);
        // đầu cô gái scale 0,3 → 1,1 → 1 rồi bóp ngang về 0 (0,85–1,03s) nhường cho đầu rắn bật ra (1,03 → 1,2 quá 1,08 → 1,34s);
        // bảng EPISODE pop 0,3 → 0,46s (quá 1,12) → 0,6s; badge độ khó từ scale 2 + mờ → 0,9 (0,64s) → 1 (0,78s).
        // Chớp mắt cô gái 0,55–0,75 s; rắn chớp 1,48–1,68 s, lè lưỡi 1,8–2,48 s (3 khung).
        const float Total = 2.5f, Hold = 0.25f;

        IEnumerator Sequence()
        {
            float t = 0f;
            while (t < Total + Hold && !finished)
            {
                t += Time.unscaledDeltaTime;
                float tt = Mathf.Min(t, Total);

                // Figma ROTATION −25° → +10° (CSS, dương = cùng chiều kim đồng hồ) → Unity đảo dấu: +25° → −10°
                float rr = -MotionLibrary.Track("404:2", "404:751", "ROTATION").S(tt, Mathf.Lerp(-25f, 10f, tt / Total));
                float rs = MotionLibrary.Track("404:2", "404:751", "SCALE_X").S(tt,
                    Tween.Keys(tt, new[] { 0f, 0.35f, Total }, new[] { 0.4f, 1f, 1f }, new System.Func<float, float>[] { Tween.CssEaseOut }));
                rays.localRotation = raysPink.localRotation = Quaternion.Euler(0, 0, rr);
                rays.localScale = raysPink.localScale = new Vector3(rs, rs, 1f);
                // bảng EPISODE lắc 1.3–1.78 s (404:835 Tag + 404:851 Label)
                float wob = -MotionLibrary.Track("404:2", "404:835", "ROTATION").S(Mathf.Min(tt, 2.49f), 0f);
                // xoay cả cụm (nền hồng + chữ + lớp viền chữ) quanh tâm bảng: Tag và Label Figma dùng chung track
                plate.localRotation = Quaternion.Euler(0, 0, -5.2f + wob);

                // cô gái
                float gx = Tween.Keys(tt, new[] { 0f, 0.22f, 0.36f, 0.85f, 1.03f, Total }, new[] { 0.3f, 1.1f, 1f, 1f, 0f, 0f },
                    new System.Func<float, float>[] { Tween.CssEaseOut, Tween.CssEaseInOut, null, Tween.CssEaseIn, null });
                float gy = Tween.Keys(tt, new[] { 0f, 0.22f, 0.36f, 0.85f, 1.03f, Total }, new[] { 0.3f, 1.1f, 1f, 1f, 1.04f, 1.04f },
                    new System.Func<float, float>[] { Tween.CssEaseOut, Tween.CssEaseInOut, null, Tween.CssEaseIn, null });
                girl.localScale = new Vector3(gx, gy, 1f);
                girlGroup.alpha = tt >= 0.06f && tt < 1.03f ? 1f : 0f;

                // rắn
                float sx = Tween.Keys(tt, new[] { 0f, 1.03f, 1.2f, 1.34f, Total }, new[] { 0f, 0f, 1.08f, 1f, 1f },
                    new System.Func<float, float>[] { null, Tween.CssEaseOut, Tween.Overshoot, null });
                float sy = Tween.Keys(tt, new[] { 0f, 1.03f, 1.2f, 1.34f, Total }, new[] { 1.04f, 1.04f, 0.97f, 1f, 1f },
                    new System.Func<float, float>[] { null, Tween.CssEaseOut, Tween.Overshoot, null });
                snake.localScale = new Vector3(sx, sy, 1f);
                snakeGroup.alpha = tt >= 1.03f ? 1f : 0f;

                // bảng EPISODE
                float ps = Tween.Keys(tt, new[] { 0f, 0.3f, 0.46f, 0.6f, Total }, new[] { 0f, 0f, 1.12f, 1f, 1f },
                    new System.Func<float, float>[] { null, Tween.CssEaseOut, Tween.Overshoot, null });
                plate.localScale = Vector3.one * ps;

                // badge độ khó
                float bs = Tween.Keys(tt, new[] { 0f, 0.5f, 0.64f, 0.78f, Total }, new[] { 2f, 2f, 0.9f, 1f, 1f },
                    new System.Func<float, float>[] { null, Tween.CssEaseIn, Tween.Overshoot, null });
                badge.localScale = Vector3.one * bs;
                badgeGroup.alpha = Tween.Keys(tt, new[] { 0f, 0.5f, 0.56f, Total }, new[] { 0f, 0f, 1f, 1f }, new System.Func<float, float>[] { null, Tween.CssEaseOut });

                // chớp mắt / lè lưỡi (opacity theo bước, vòng 2,5 s)
                girlBlink.color = new Color(1, 1, 1, In(tt, 0.55f, 0.75f) ? 1f : 0f);
                snakeBlink.color = new Color(1, 1, 1, In(tt, 1.48f, 1.68f) ? 1f : 0f);
                tongues[0].color = new Color(1, 1, 1, In(tt, 1.8f, 1.86f) || In(tt, 2.1f, 2.16f) || In(tt, 2.21f, 2.26f) || In(tt, 2.42f, 2.48f) ? 1f : 0f);
                tongues[1].color = new Color(1, 1, 1, In(tt, 1.86f, 1.92f) || In(tt, 2.04f, 2.1f) || In(tt, 2.26f, 2.31f) || In(tt, 2.37f, 2.42f) ? 1f : 0f);
                tongues[2].color = new Color(1, 1, 1, In(tt, 1.92f, 2.04f) || In(tt, 2.31f, 2.37f) ? 1f : 0f);
                yield return null;
            }
            Finish();
        }

        static bool In(float t, float a, float b) => t >= a && t < b;

        void Skip() { if (!finished) Finish(); }

        void Finish()
        {
            if (finished) return;
            finished = true;
            StopAllCoroutines();
            if (onBackdropHandoff != null)
            {
                dim.enabled = false;
                onBackdropHandoff();
                onBackdropHandoff = null;
            }
            var cb = onDone; onDone = null;
            Hide(0.25f, cb);
        }
    }
}
