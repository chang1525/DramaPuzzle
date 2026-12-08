using System;
using System.Collections;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Flow
{
    /// <summary>
    /// Loading (Figma 317:286): mặt người và rắn chớp mắt khi vạch quét chạy theo đầu rắn trên thanh tiến độ.
    /// </summary>
    public sealed class LoadingScreen : ScreenBase
    {
        [SerializeField, HideInInspector] RectTransform snakeClip, girlClip, girlArt, sweep;
        [SerializeField, HideInInspector] RectTransform titleDrama, titleDramaExtrude, titlePuzzle, titlePuzzleExtrude;
        [SerializeField, HideInInspector] RoundedBox fillBox;
        [SerializeField, HideInInspector] Image glow, girlBlinkClosed, girlBlinkHalf, snakeBlinkClosed, wipeLineImg, wipeGlowImg;
        [SerializeField, HideInInspector] TextMeshProUGUI loadingLabel;
        [SerializeField, HideInInspector] RectTransform[] hearts, sparkles;
        public float Progress { get; private set; }

        static readonly Vector2[] HeartC = { new Vector2(64.83f, 186.8f), new Vector2(991.46f, 348.15f), new Vector2(80.76f, 544.73f) };
        static readonly float[] HeartDelay = { 0f, 0.6f, 1.2f }, HeartAngle = { 14f, -12f, 8f };
        static readonly Vector2[] SparkC = { new Vector2(208f, 638f), new Vector2(900f, 200f), new Vector2(52f, 402f), new Vector2(1018f, 488f) };
        static readonly float[] SparkDelay = { 0f, 0.35f, 0.7f, 1.05f };
        static readonly Func<float, float> Reveal = Tween.Bezier(0.45f, 0.05f, 0.55f, 0.95f);
        static readonly Func<float, float> EIO = Tween.CssEaseInOut, EO = Tween.CssEaseOut, EI = Tween.CssEaseIn;
        static readonly float[] GirlBlinks = { 0.95f, 1.95f, 2.53f };
        static readonly float[] SnakeBlinks = { 2.53f, 3.69f, 5.20f, 6.30f };
        static readonly float[] PuzzleScaleTimes = { 0f, SweepEnd, 4.8f, 5.15f };
        static readonly float[] PuzzleScales = { 1f, 1f, 1.12f, 1f };
        static readonly Func<float, float>[] PuzzleScaleEases = { null, EO, EIO };
        static readonly float[] WipeTimes = { 0f, SweepStart, 0.7f, SweepEnd, 4.88f };
        static readonly float[] WipeAlphas = { 0f, 0f, 1f, 1f, 0f };
        static readonly Func<float, float>[] WipeEases = { null, EO, null, EI };
        static readonly string[] LoadingSteps = { "Loading", "Loading.", "Loading..", "Loading..." };

        const float SweepStart = 0.4f, SweepEnd = 4.6f;
        const float BarLeft = 60f, BarWidth = 960f, BarTop = 2130f, BarHeight = 72f;
        const float ArtHeight = 1500f, DotStep = 0.28f, DotCycle = 1.24f;
        public const float TotalSeconds = 7f;

        public static LoadingScreen Build(Transform parent, FlowArt art)
        {
            var s = Create<LoadingScreen>("Screen - Loading", parent);
            s.Create(art);
            return s;
        }

        void Create(FlowArt art)
        {
            var root = (RectTransform)transform;
            var bg = Ui.Stretch("BG - Gradient", root).gameObject.AddComponent<Image>();
            bg.sprite = Ui.VerticalGradient(Palette.Hex(0x3A2150), Palette.Hex(0x6B2F6E));
            bg.raycastTarget = true; // chặn bấm xuyên khi đang load
            Ui.Img("BG - Pattern", root, 0, 0, art.loadBgPattern);
            glow = Ui.Img("BG - Glow", root, 90, 620, art.loadBgGlow);
            CreateTitle(root, art);

            // Nhân vật: rắn hiện dần từ trái sang, cô gái co dần về phải; lớp chớp mắt chồng lên (Figma 317:368/369/373).
            snakeClip = Ui.Rect("Snake Reveal", root, 0, 640, 0, ArtHeight);
            snakeClip.gameObject.AddComponent<RectMask2D>();
            Ui.Img("Art - Snake", snakeClip, BarLeft, 0, art.loadSnake, BarWidth, ArtHeight);
            snakeBlinkClosed = Ui.Img("Art - Snake Blink Closed", snakeClip, BarLeft, 0, art.loadSnakeBlinkClosed, BarWidth, ArtHeight);
            girlClip = Ui.Rect("Girl Reveal", root, BarLeft, 640, BarWidth, ArtHeight);
            girlClip.gameObject.AddComponent<RectMask2D>();
            girlArt = Ui.Rect("Girl Art", girlClip, 0, 0, BarWidth, ArtHeight);
            Ui.Img("Art - Girl", girlArt, 0, 0, art.loadGirl, BarWidth, ArtHeight);
            girlBlinkClosed = Ui.Img("Art - Girl Blink Closed", girlArt, 0, 0, art.loadGirlBlinkClosed, BarWidth, ArtHeight);
            girlBlinkHalf = Ui.Img("Art - Girl Blink Half", girlArt, 0, 0, art.loadGirlBlinkHalf, BarWidth, ArtHeight);

            // 3 tim + 4 sparkle (317:375 / 317:385): tâm theo hộp Figma, ảnh đã xoay sẵn @2x
            hearts = new[]
            {
                Ui.ImgCentered("Heart 1", root, HeartC[0].x, HeartC[0].y, art.loadHeartsFx[0], 91, 91).rectTransform,
                Ui.ImgCentered("Heart 2", root, HeartC[1].x, HeartC[1].y, art.loadHeartsFx[1], 75, 75).rectTransform,
                Ui.ImgCentered("Heart 3", root, HeartC[2].x, HeartC[2].y, art.loadHeartsFx[2], 67, 67).rectTransform,
            };
            sparkles = new[]
            {
                Ui.ImgCentered("Sparkle 1", root, SparkC[0].x, SparkC[0].y, art.loadSparklesFx[0], 82, 82).rectTransform,
                Ui.ImgCentered("Sparkle 2", root, SparkC[1].x, SparkC[1].y, art.loadSparklesFx[1], 59, 59).rectTransform,
                Ui.ImgCentered("Sparkle 3", root, SparkC[2].x, SparkC[2].y, art.loadSparklesFx[2], 65, 65).rectTransform,
                Ui.ImgCentered("Sparkle 4", root, SparkC[3].x, SparkC[3].y, art.loadSparklesFx[3], 53, 53).rectTransform,
            };

            // Thanh tiến độ (Bar - Track #FFD6E8, Fill #8CC74A, viền ink 6, radius 36)
            Ui.Box("Bar - Track", root, BarLeft, BarTop, BarWidth, BarHeight, Palette.Hex(0xFFD6E8), 36f, 6f);
            fillBox = Ui.Box("Bar - Fill (Snake Skin)", root, BarLeft, BarTop, 0, BarHeight, Palette.Hex(0x8CC74A), 36f, 6f);

            float knobCenterY = BarTop + BarHeight / 2f;
            sweep = Ui.Rect("Loading Sweep", root, BarLeft, 0, 0, 0);
            wipeGlowImg = Ui.Img("FX - Reveal Glow", sweep, -15, 694, null, 30, knobCenterY - 688f);
            wipeLineImg = Ui.Img("FX - Reveal Line", sweep, -3, 700, null, 6, knobCenterY - 700f);
            Ui.Img("Bar - Knob", sweep, -55, knobCenterY - 55f, art.loadKnob, 110, 110);

            // Canh mép trái theo dòng đủ ba chấm (187,48 px) để chữ đứng yên khi đổi nhịp.
            loadingLabel = Ui.Text("Text - Loading", root, LoadingSteps[0], 446.26f, 2250, 400,
                TextStyles.Bold, 44, Palette.White, 3.8f, 1f);
            loadingLabel.textWrappingMode = TextWrappingModes.NoWrap;
            Pose(0f);
        }

        void CreateTitle(RectTransform root, FlowArt art)
        {
            if (art.loadTitleDrama == null || art.loadTitleDramaExtrude == null ||
                art.loadTitlePuzzle == null || art.loadTitlePuzzleExtrude == null)
            {
                titlePuzzle = Tween.CenterPivot(Ui.Img("Title - Drama Puzzle", root, 61.86f, 150, art.loadTitle, 947, 529).rectTransform);
                return;
            }

            var dramaPivot = new Vector2(500.39f, 331.06f);
            var puzzlePivot = new Vector2(586.41f, 506.94f);
            titlePuzzleExtrude = TitleLayer(root, "Title - PUZZLE Extrude", art.loadTitlePuzzleExtrude,
                puzzlePivot, new Rect(180.87f, 418.22f, 824.37f, 224.92f));
            titleDramaExtrude = TitleLayer(root, "Title - DRAMA Extrude", art.loadTitleDramaExtrude,
                dramaPivot, new Rect(62.13f, 224.74f, 879.04f, 265.18f));
            titleDrama = TitleLayer(root, "Title - DRAMA", art.loadTitleDrama,
                dramaPivot, new Rect(58.13f, 206.74f, 879.04f, 265.18f));
            titlePuzzle = TitleLayer(root, "Title - PUZZLE", art.loadTitlePuzzle,
                puzzlePivot, new Rect(176.87f, 400.22f, 824.37f, 224.92f));
        }

        static RectTransform TitleLayer(RectTransform root, string name, Sprite sprite, Vector2 pivot, Rect bounds)
        {
            var layer = Ui.CenterRect(name, root, pivot.x, pivot.y, 0, 0);
            Ui.Img("Art", layer, bounds.x - pivot.x, bounds.y - pivot.y, sprite, bounds.width, bounds.height);
            return layer;
        }

        /// <summary>Tư thế toàn màn tại t giây (public để test / chụp ảnh theo thời gian).</summary>
        public void Pose(float t)
        {
            float sweepPhase = Mathf.Clamp01((t - SweepStart) / (SweepEnd - SweepStart));
            SetProgress(Reveal(sweepPhase));
            PoseTitle(t);
            int dots = Mathf.Min(3, Mathf.FloorToInt(Mathf.Repeat(t, DotCycle) / DotStep));
            loadingLabel.text = LoadingSteps[dots];

            // quầng nền thở 0,55 ↔ 1 mỗi 1,75 s
            glow.color = new Color(1, 1, 1, Tween.Keys(Mathf.Repeat(t, 3.5f), new[] { 0f, 1.75f, 3.5f }, new[] { 0.55f, 1f, 0.55f }, new[] { EIO, EIO }));
            // Vạch chỉ mờ đi sau khi đầu rắn tới cuối thanh.
            float la = Tween.Keys(t, WipeTimes, WipeAlphas, WipeEases);
            wipeLineImg.color = new Color(1, 1, 1, la);
            wipeGlowImg.color = new Color(1f, 0.56f, 0.77f, 0.30f * la);

            float girlBlink = BlinkElapsed(t + 0.05f, GirlBlinks);
            girlBlinkClosed.color = new Color(1, 1, 1, In(girlBlink, 0.05f, 0.19f) ? 1f : 0f);
            girlBlinkHalf.color = new Color(1, 1, 1, In(girlBlink, 0f, 0.05f) || In(girlBlink, 0.19f, 0.24f) ? 1f : 0f);
            snakeBlinkClosed.color = new Color(1, 1, 1, In(BlinkElapsed(t, SnakeBlinks), 0f, 0.12f) ? 1f : 0f);
            // tim nhấp nhô 28 px theo trục đã xoay của từng tim; sparkle thở 0,6 ↔ 1,25 mỗi 0,6 s
            for (int i = 0; i < 3; i++)
            {
                float ty = t < HeartDelay[i] ? 0f : Tween.Keys(Mathf.Repeat(t - HeartDelay[i], 3.2f), new[] { 0f, 1.6f, 3.2f }, new[] { 0f, -28f, 0f }, new[] { EIO, EIO });
                float th = HeartAngle[i] * Mathf.Deg2Rad;
                hearts[i].anchoredPosition = new Vector2(HeartC[i].x + ty * Mathf.Sin(th), -(HeartC[i].y + ty * Mathf.Cos(th)));
            }
            for (int i = 0; i < 4; i++)
            {
                float sc = t < SparkDelay[i] ? 0.6f : Tween.Keys(Mathf.Repeat(t - SparkDelay[i], 1.2f), new[] { 0f, 0.6f, 1.2f }, new[] { 0.6f, 1.25f, 0.6f }, new[] { EIO, EIO });
                sparkles[i].localScale = Vector3.one * sc;
            }
        }

        void PoseTitle(float t)
        {
            titlePuzzle.localScale = Vector3.one * Tween.Keys(t, PuzzleScaleTimes, PuzzleScales, PuzzleScaleEases);
            if (titleDrama == null) return;

            float phase = Mathf.Repeat(t, 1f);
            float firstAngle = phase < 0.5f ? 1.5f : -1.5f;
            float angle = Mathf.Lerp(firstAngle, -firstAngle, EIO(Mathf.Repeat(phase, 0.5f) * 2f));
            titleDrama.localRotation = titleDramaExtrude.localRotation = Quaternion.Euler(0f, 0f, -angle);
            titlePuzzle.localRotation = titlePuzzleExtrude.localRotation = Quaternion.Euler(0f, 0f, angle);
            titlePuzzleExtrude.localScale = titlePuzzle.localScale;
        }

        static float BlinkElapsed(float t, float[] closedStarts)
        {
            for (int i = closedStarts.Length - 1; i >= 0; i--)
                if (t >= closedStarts[i]) return t - closedStarts[i];
            return float.PositiveInfinity;
        }

        static bool In(float t, float a, float b) => t >= a && t < b;

        public void SetProgress(float p)
        {
            Progress = Mathf.Clamp01(p);
            float fillWidth = BarWidth * Progress;
            float x = BarLeft + fillWidth;
            sweep.anchoredPosition = new Vector2(x, 0f);
            snakeClip.sizeDelta = new Vector2(x, ArtHeight);
            girlClip.anchoredPosition = new Vector2(x, girlClip.anchoredPosition.y);
            girlClip.sizeDelta = new Vector2(BarWidth - fillWidth, ArtHeight);
            girlArt.anchoredPosition = new Vector2(-fillWidth, 0f);
            girlClip.gameObject.SetActive(Progress < 1f);
            fillBox.rectTransform.sizeDelta = new Vector2(fillWidth, BarHeight);
            fillBox.enabled = fillWidth > 0f;
        }

        /// <summary>Chạy timeline Loading của Figma (TotalSeconds) rồi gọi done. Tham số duration giữ cho tương thích, bỏ qua.</summary>
        public void Run(float duration, Action done)
        {
            StartCoroutine(RunRoutine(done));
        }

        IEnumerator RunRoutine(Action done)
        {
            float t = 0f;
            while (t < TotalSeconds)
            {
                Pose(t);
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            Pose(TotalSeconds);
            done?.Invoke();
        }
    }
}
