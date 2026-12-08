using System;
using System.Collections;
using System.Collections.Generic;
using DramaPuzzle.Core.Levels;
using DramaPuzzle.Game.Content;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Flow
{
    public struct PillModel { public int Index; public int EpisodeNumber; public bool Unlocked; }

    public sealed class MainModel
    {
        public int Gold, Tickets;
        public string TicketTimer = "";
        public int EpisodeNumber;
        public string Teaser = "";
        public LevelPackage Package;
        public LevelDefinition Level;   // để chọn 2 nhân vật cho khung tập
        public Difficulty Difficulty;
        public bool Unlocked = true;
        public bool Completed;           // true → nút REPLAY
        public int ExposeReward;         // > 0 → chip "+N" trên nút PLAY
        public List<PillModel> Pills = new List<PillModel>();
    }

    /// <summary>
    /// Main (Figma 374:241 Main · EP.02 / 384:2 Main · Intro): HUD, khung tập hiện tại (cảnh BG + 2 nhân vật của chính level,
    /// câu giới thiệu), các tập kế tiếp dạng viên thuốc (mở = ▶, khoá = 🔒), mascot, nút PLAY/REPLAY + huy hiệu độ khó, thanh điều hướng.
    /// Mỗi episode giữ một view. Feed co giãn theo số dòng caption và tween các view tới vai trò mới.
    /// </summary>
    public sealed class MainScreen : ScreenBase
    {
        public const float MorphSeconds = 0.55f;

        FlowArt art;
        TextMeshProUGUI coins, timer, tickets, playText, badgeText, chipText;
        RoundedBox badgeBox;
        readonly SortedDictionary<int, MainEpisodeView> episodes = new SortedDictionary<int, MainEpisodeView>();
        RectTransform feed;
        MainModel pending;
        int displayedEpisode;
        float morphTime;
        Coroutine shakeRoutine;
        bool playAllowed = true;
        GameObject chipObj;
        Button playButton;
        Image playShape;
        Material grayMaterial;
        bool playLocked;
        RectTransform mascotGroup, playGroup, chipRect;
        Image[] mascotFaces;
        Vector2 mascotBase, chipBase;
        Coroutine idleRoutine;

        public event Action PlayPressed;
        public event Action<int> PillPressed;
        public event Action MessagesPressed;
        public event Action SettingsPressed, ShopPressed;
        /// <summary>+1 = vuốt lên, −1 = vuốt xuống (AppFlow quyết định tập đích).</summary>
        public event Action<int> Swiped;
        public bool IsBusy => pending != null;
        /// <summary>Chỉ để kiểm thử: nhân thời lượng chuyển tập (chụp giữa chuyển động).</summary>
        public static float DebugSlowMotion = 1f;

        public static MainScreen Build(Transform parent, FlowArt art, GameplayArt gameplayArt)
        {
            var s = Create<MainScreen>("Screen - Main", parent);
            s.art = art;
            s.CreateUi();
            s.gameObject.AddComponent<SwipeDetector>().Swiped += d => s.Swiped?.Invoke(d);
            return s;
        }

        void CreateUi()
        {
            var root = (RectTransform)transform;
            var bg = Ui.Stretch("Background", root).gameObject.AddComponent<Image>();
            bg.color = Palette.Cream; bg.raycastTarget = true;

            feed = Ui.Stretch("Feed", root);
            feed.gameObject.AddComponent<RectMask2D>();

            // ---- Mascot (sau nút PLAY)
            // Art - Mascot Popcorn (370:9): xoay / nhấp nhô / squash quanh tâm khung 945x874 (tâm nằm ngoài mép phải 1080 → pivot 0,7217); các khung mặt chớp / nhếch / lè lưỡi chồng lên
            mascotGroup = Ui.Rect("Art - Mascot Popcorn", root, 426, 918, 655, 875);
            SetPivotKeep(mascotGroup, new Vector2(0.7217f, 0.5001f));
            mascotBase = mascotGroup.anchoredPosition;
            Ui.Img("Face - Base", mascotGroup, 0, 0, art.mainMascot, 655, 875);
            mascotFaces = new Image[art.mascotFaces.Length];
            for (int i = 0; i < mascotFaces.Length; i++)
            {
                mascotFaces[i] = Ui.Img("Face - " + FaceNames[i], mascotGroup, 0, 0, art.mascotFaces[i], 655, 875);
                mascotFaces[i].color = new Color(1, 1, 1, 0);
            }

            // ---- PLAY / REPLAY
            Ui.Img("Deco - Dash", root, 853, 1710, art.playDeco);
            var shapeSize = art.playShape.rect.size;
            playGroup = Tween.CenterPivot(Ui.Rect("Button - Play", root, 119.7f, 1742.5f, shapeSize.x, shapeSize.y));
            var playRt = Ui.Img("Shape", playGroup, 0, 0, art.playShape);
            playShape = playRt;
            var gray = Resources.Load<Shader>("Shaders/UIGrayscale");
            if (gray != null) grayMaterial = new Material(gray);
            playButton = Ui.MakeButton(playRt.gameObject, () => PlayPressed?.Invoke(), tapSound: false, visuals: new[] { playGroup });
            playText = Ui.Text("Label", playGroup, "PLAY", 513.2f - 119.7f, 1799f - 1742.5f, 700, TextStyles.Bold, 170, Palette.White, 9f, 1f, center: true);
            playText.textWrappingMode = TextWrappingModes.NoWrap;

            var badge = Ui.CenterRect("Badge - Difficulty", root, 197.4f, 1725f, 269f, 134f, 11.8f);
            badgeBox = Ui.Box("Background", badge, 0, 0, 269, 134, Palette.SkySoft, 52f, 6f);
            badgeText = Ui.Text("Label", badge, "NORMAL", 134.5f, 38f, 260, TextStyles.Bold, 54, Palette.White, 4f, 0.92f, center: true);
            badgeText.textWrappingMode = TextWrappingModes.NoWrap;

            chipObj = Ui.Rect("Chip - Reward", root, 648, 1700, 204, 80).gameObject;
            var chipRt = (RectTransform)chipObj.transform;
            Tween.CenterPivot(chipRt);
            IdlePulse.Attach(chipObj, IdlePulse.Reward); // chip "+N" = phần thưởng (GDD §8.4)
            chipRect = chipRt; chipBase = chipRt.anchoredPosition;
            Ui.Box("Background", chipRt, 0, 0, 204, 80, Palette.Lemon, 40f, 5f);
            Ui.Img("Coin", chipRt, 10, 9, art.hudCoin, 62, 61);
            chipText = Ui.Text("Amount", chipRt, "+50", 82, 14, 110, TextStyles.Bold, 46, Palette.Ink, 0f, 1.05f);
            chipText.textWrappingMode = TextWrappingModes.NoWrap;

            // ---- HUD
            var coinPill = Ui.Box("Pill - Coins", root, 83.97f, 145.35f, 235.08f, 88.78f, Palette.White, 44.4f, 5f);
            var coinIcon = Ui.Img("Icon - Coin", root, 34, 114, art.hudCoin);
            coins = Ui.CoinBalance(root, "150");
            Ui.MakeButton(Ui.Rect("Hit - Coins", root, 34f, 114f, 286f, 152f).gameObject, () => ShopPressed?.Invoke(), true,
                new RectTransform[] { coinPill.rectTransform, coinIcon.rectTransform, coins.rectTransform });
            Ui.Box("Pill - Lives", root, 390.49f, 139.41f, 258.51f, 84.16f, Palette.White, 42f, 5f);
            Ui.Img("Bubble - Lives", root, 365, 139.6f, art.hudBubble);
            Ui.Img("Icon / Heart", root, 391, 160.6f, art.hudHeart);
            Ui.Box("Shape - Circle", root, 428, 196.59f, 41.3f, 41f, Palette.White, 20.5f, 4f);
            tickets = Ui.Text("Tickets", root, "5", 448.65f, 202f, 40, TextStyles.Bold, 32, Palette.Ink, 0f, 1f, center: true);
            timer = Ui.Text("Timer", root, "29:10", 545f, 157.5f, 150, TextStyles.Bold, 48, Palette.Ink, 0f, 1f, center: true);
            var add = Ui.Img("Button - Add Messages", root, 618, 147, art.hudAdd);
            Ui.MakeButton(add.gameObject, () => MessagesPressed?.Invoke(), tapSound: false);
            var gear = Ui.Img("Button - Settings", root, 929, 143.7f, art.hudGear);
            Ui.MakeButton(gear.gameObject, () => SettingsPressed?.Invoke(), tapSound: false);

        }

        static void SetPivotKeep(RectTransform rt, Vector2 pivot)
        {
            var size = rt.sizeDelta;
            rt.pivot = pivot;
            rt.anchoredPosition += new Vector2(pivot.x * size.x, -(1f - pivot.y) * size.y);
        }

        // ------------------------------------------------------------------ Idle motion (Figma, vòng lặp 5 s)
        static readonly string[] FaceNames = { "Blink Half", "Blink", "Smirk In", "Smirk", "Tongue 1", "Tongue 2", "Tongue" };
        static readonly Func<float, float> EIO = Tween.CssEaseInOut, EO = Tween.CssEaseOut, OV = Tween.Overshoot;
        static readonly float[] Q = { 0f, 1.25f, 2.5f, 3.75f, 5f };
        static readonly float[] MascotRot = { 0f, -1.5f, 0f, 1.5f, 0f }, MascotY = { 0f, -14f, 0f, -14f, 0f };
        static readonly float[] SqT = { 0f, 2.9f, 3.0f, 3.28f, 3.5f, 3.68f, 4.5f, 4.58f, 4.85f, 5f };
        static readonly float[] SqX = { 1f, 1f, 1.035f, 1f, 1.02f, 1f, 1f, 0.98f, 1f, 1f }, SqY = { 1f, 1f, 0.97f, 1f, 0.985f, 1f, 1f, 1.02f, 1f, 1f };
        static readonly float[] TagT = { 0f, 1.3f, 1.38f, 1.48f, 1.58f, 1.68f, 1.78f, 3.8f, 3.88f, 3.98f, 4.08f, 4.18f, 4.28f, 5f };
        static readonly float[] TagV = { 0f, 0f, -7f, 6f, -4f, 2f, 0f, 0f, -7f, 6f, -4f, 2f, 0f, 0f };
        static readonly float[] LockT = { 0f, 4.0f, 4.07f, 4.15f, 4.23f, 4.32f, 5f }, LockV = { 0f, 0f, -14f, 11f, -6f, 0f, 0f };
        static readonly float[] PlayT = { 0f, 0.55f, 1.25f, 1.8f, 2.5f, 3.05f, 3.75f, 4.3f, 5f }, PlayV = { 1f, 0.95f, 1f, 0.95f, 1f, 0.95f, 1f, 0.95f, 1f };
        static readonly float[] ChipT = { 0f, 0.6f, 1.25f, 1.85f, 2.5f, 3.1f, 3.75f, 4.35f, 5f }, ChipV = { 0f, -9f, 0f, -9f, 0f, -9f, 0f, -9f, 0f };
        // cửa sổ hiện (giây) của từng khung mặt, theo thứ tự FaceNames
        static readonly float[][] FaceWin =
        {
            new[] { 0.8f, 0.86f, 0.98f, 1.04f, 2.1f, 2.15f, 2.24f, 2.29f },
            new[] { 0.86f, 0.98f, 2.15f, 2.24f },
            new[] { 2.9f, 3.02f, 4.5f, 4.6f },
            new[] { 3.02f, 3.4f, 3.8f, 3.9f, 4.26f, 4.5f },
            new[] { 3.4f, 3.46f, 3.74f, 3.8f, 3.9f, 3.95f, 4.2f, 4.26f },
            new[] { 3.46f, 3.52f, 3.68f, 3.74f, 3.95f, 4.0f, 4.14f, 4.2f },
            new[] { 3.52f, 3.68f, 4.0f, 4.14f },
        };

        protected override void OnShown()
        {
            if (idleRoutine != null) StopCoroutine(idleRoutine);
            idleRoutine = StartCoroutine(IdleMotion());
        }

        IEnumerator IdleMotion()
        {
            float t = 0f;
            while (true)
            {
                IdlePose(t);
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        /// <summary>Tư thế các phần tử Main tại t giây (lặp 5 s). Public để kiểm thử.</summary>
        public void IdlePose(float t)
        {
            float p = Mathf.Repeat(t, 5f);
            if (mascotGroup != null)
            {
                float rot = Tween.Keys(p, Q, MascotRot, new[] { EIO, EIO, EIO, EIO });
                float ty = Tween.Keys(p, Q, MascotY, new[] { EIO, EIO, EIO, EIO });
                var sq = new Func<float, float>[] { null, EO, OV, EO, OV, null, EO, OV, null };
                mascotGroup.localRotation = Quaternion.Euler(0, 0, -rot);
                mascotGroup.localScale = new Vector3(Tween.Keys(p, SqT, SqX, sq), Tween.Keys(p, SqT, SqY, sq), 1f);
                mascotGroup.anchoredPosition = mascotBase + new Vector2(0f, -ty);
                for (int i = 0; i < mascotFaces.Length; i++)
                {
                    bool on = false; var w = FaceWin[i];
                    for (int k = 0; k < w.Length; k += 2) if (p >= w[k] && p < w[k + 1]) on = true;
                    mascotFaces[i].color = new Color(1, 1, 1, on ? 1f : 0f);
                }
            }
            float tag = Tween.Keys(p, TagT, TagV, new[] { null, EIO, EIO, EIO, EIO, EIO, null, EIO, EIO, EIO, EIO, EIO, null });
            float lk = Tween.Keys(p, LockT, LockV, new[] { null, EO, EIO, EIO, EO, null });
            foreach (var view in episodes.Values) view.Wobble(tag, lk);
            if (playGroup != null) playGroup.localScale = playLocked ? Vector3.one : Vector3.one * Tween.Keys(p, PlayT, PlayV, new[] { EIO, EIO, EIO, EIO, EIO, EIO, EIO, EIO });
            if (chipRect != null)
            {
                float cy = Tween.Keys(p, ChipT, ChipV, new[] { EIO, EIO, EIO, EIO, EIO, EIO, EIO, EIO });
                const float th = 6f * Mathf.Deg2Rad; // chip nghiêng 6° → nhấp nhô theo trục đã xoay
                chipRect.anchoredPosition = chipBase + new Vector2(cy * Mathf.Sin(th), -cy * Mathf.Cos(th));
            }
        }

        // ------------------------------------------------------------------ Dữ liệu
        public void Refresh(MainModel model)
        {
            StopShake();
            LayOutFeed(model, false);
            Commit(model);
        }

        void LayOutFeed(MainModel model, bool animate)
        {
            int previous = pending?.EpisodeNumber ?? displayedEpisode;
            var active = GetEpisode(model.EpisodeNumber, previous);
            active.SetDetails(model);
            for (int i = 0; i < model.Pills.Count && i < 3; i++)
            {
                var info = model.Pills[i];
                GetEpisode(info.EpisodeNumber, previous).SetPill(info.Index, info.Unlocked);
            }

            foreach (var view in episodes.Values)
            {
                if (view == active)
                {
                    view.MoveTo(view.Expanded(), animate);
                    continue;
                }

                int slot = -1;
                for (int i = 0; i < model.Pills.Count && i < 3; i++)
                    if (model.Pills[i].EpisodeNumber == view.Number) { slot = i; break; }

                float y = slot >= 0
                    ? MainEpisodeView.FirstPillY + MainEpisodeView.PillStep * slot + active.CaptionExtra
                    : ParkedY(view.Number, model.EpisodeNumber);
                view.MoveTo(view.Compact(y, slot >= 0), animate);
            }
        }

        MainEpisodeView GetEpisode(int number, int selection)
        {
            if (episodes.TryGetValue(number, out var view)) return view;
            view = new MainEpisodeView(number, feed, art, index => PillPressed?.Invoke(index));
            int order = 0;
            foreach (int existing in episodes.Keys)
            {
                if (existing >= number) break;
                order++;
            }
            view.Root.SetSiblingIndex(order);
            view.MoveTo(view.Compact(ParkedY(number, selection), false), false);
            episodes.Add(number, view);
            return view;
        }

        static float ParkedY(int number, int active) => number < active ? -260f : 2600f;

        void ApplyShared(MainModel m)
        {
            playText.text = m.Completed ? "REPLAY" : "PLAY";
            // tập chưa chơi được: nút xám, đứng yên (vẫn bấm được để hiện popup Episode Locked)
            playLocked = !m.Unlocked;
            playShape.material = playLocked ? grayMaterial : null;
            chipObj.SetActive(!m.Completed && m.ExposeReward > 0);
            chipText.text = "+" + m.ExposeReward;
            ApplyBadge(m.Difficulty);
        }

        /// <summary>Retarget from the pose already drawn. All views share one clock.</summary>
        public void Transition(MainModel model)
        {
            if ((pending?.EpisodeNumber ?? displayedEpisode) == model.EpisodeNumber) return;
            StopShake();
            LayOutFeed(model, true);
            pending = model;
            morphTime = 0f;
            playButton.interactable = false;
            SetHud(model.Gold, model.Tickets, model.TicketTimer);
            DramaPuzzle.Game.Audio.AudioManager.Play(DramaPuzzle.Game.Audio.Sfx.EpisodeSwipe);
        }

        internal bool IsTransitioning => pending != null;

        internal void SetInput(bool enabled) => Group.interactable = Group.blocksRaycasts = enabled;

        void Update()
        {
            if (pending != null)
                Pose(morphTime + Time.unscaledDeltaTime / Mathf.Max(0.01f, DebugSlowMotion));
        }

        /// <summary>Sample the active 0.55-second transition, in seconds.</summary>
        public void Pose(float seconds)
        {
            if (pending == null) return;
            morphTime = Mathf.Clamp(seconds, 0f, MorphSeconds);
            if (morphTime >= MorphSeconds)
            {
                foreach (var view in episodes.Values) view.Complete();
                Commit(pending);
                return;
            }
            float progress = Tween.GentleSpring(morphTime, MorphSeconds);
            foreach (var view in episodes.Values) view.Pose(progress);
        }

        void Commit(MainModel model)
        {
            pending = null;
            displayedEpisode = model.EpisodeNumber;
            SetHud(model.Gold, model.Tickets, model.TicketTimer);
            ApplyShared(model);
            playButton.interactable = playAllowed;
        }

        void OnDisable()
        {
            shakeRoutine = null;
            if (pending != null) Pose(MorphSeconds);
        }

        void StopShake()
        {
            if (shakeRoutine == null) return;
            StopCoroutine(shakeRoutine);
            shakeRoutine = null;
            if (episodes.TryGetValue(displayedEpisode, out var view))
                view.Root.anchoredPosition = Vector2.zero;
        }

        /// <summary>Rung nhẹ thẻ khi bấm PLAY ở tập còn khoá.</summary>
        public void ShakeCard()
        {
            if (IsBusy || !episodes.TryGetValue(displayedEpisode, out var view)) return;
            StopShake();
            shakeRoutine = StartCoroutine(Tween.Shake(view.Root, 16f, 0.3f));
        }

        public void SetHud(int gold, int ticketCount, string ticketTimer)
        {
            coins.text = gold.ToString();
            tickets.text = ticketCount.ToString();
            timer.text = ticketTimer;
        }

        void ApplyBadge(Difficulty d)
        {
            Color c; string label;
            switch (d)
            {
                case Difficulty.Medium: c = Palette.Hex(0xFF9A3C); label = "MEDIUM"; break;
                case Difficulty.Hard: c = Palette.Hex(0xF2545B); label = "HARD"; break;
                case Difficulty.SuperHard: c = Palette.Hex(0x7B4DD6); label = "SUPER\nHARD"; break;
                default: c = Palette.SkySoft; label = "NORMAL"; break;
            }
            badgeBox.Fill = c;
            badgeText.text = label;
            ((RectTransform)badgeText.transform).anchoredPosition = new Vector2(4.5f, -(d == Difficulty.SuperHard ? 20f : 38f));
        }

        public void SetPlayInteractable(bool on)
        {
            playAllowed = on;
            if (playButton != null) playButton.interactable = on && !IsBusy;
        }
    }
}
