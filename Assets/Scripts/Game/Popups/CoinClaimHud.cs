using System;
using DramaPuzzle.Core.Motion;
using DramaPuzzle.Game.Gameplay;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Popups
{
    /// <summary>
    /// Ô xu + ô Message nằm trên lớp dim của Drama Exposed (Figma 469:2, group 689:23) và hiệu ứng xu bay vào ô xu
    /// (section "09 · Nhận xu"). Toạ độ theo khung 1080×2340, Y hướng xuống.
    /// </summary>
    public sealed class CoinClaimHud : MonoBehaviour
    {
        // Tâm icon xu (689:5) và tâm group "Coins" (689:2)
        const float IconX = 99.967f, IconY = 189.737f, PillX = 188.507f, PillY = 189.737f;
        // Ảnh xu trong khung icon 84×84 (689:6)
        public const float CoinW = 129.952f, CoinH = 128.509f;

        [SerializeField, HideInInspector] RectTransform hud, pill, icon, fx;
        [SerializeField, HideInInspector] CanvasGroup hudGroup;
        [SerializeField, HideInInspector] TextMeshProUGUI coins, tickets, timer;
        [SerializeField, HideInInspector] Sprite coinSprite;

        CoinClaimMotion motion;
        Image[] flyers, sparkles;
        Vector2 origin;

        /// <summary>HUD là con của <paramref name="root"/> tại <paramref name="siblingIndex"/> (ngay trên dim);
        /// lớp xu bay nằm trên cùng — gọi <see cref="BuildFxLayer"/> sau khi dựng xong popup.</summary>
        public static CoinClaimHud Build(RectTransform root, int siblingIndex, GameplayArt art, Action messages)
        {
            var rt = Ui.Stretch("HUD · Coins + Messages", root);
            rt.SetSiblingIndex(siblingIndex);
            var h = rt.gameObject.AddComponent<CoinClaimHud>();
            h.Create(rt, art, messages);
            return h;
        }

        void Create(RectTransform rt, GameplayArt art, Action messages)
        {
            hud = rt;
            hudGroup = rt.gameObject.AddComponent<CanvasGroup>();
            coinSprite = art.hudCoin;

            pill = Ui.CenterRect("Coins", rt, PillX, PillY, 261.08f, 88.778f);
            // con của pill đặt theo toạ độ màn: lớp phụ bù gốc để giữ nguyên số đo Figma
            var inner = Ui.Rect("Content", pill, -57.967f, -145.348f, 1080f, 2340f);
            // Viền Figma 5 px nằm giữa mép (CENTER) → khung vẽ = hộp node nới 2,5 px mỗi phía
            Ui.Box("Pill - Coins", inner, 81.467f, 142.848f, 240.08f, 93.778f, Palette.White, 46.889f, 5f);
            coins = Ui.CoinBalance(inner, "0");
            icon = Ui.ImgCentered("Icon - Coin", inner, IconX, IconY, coinSprite, CoinW, CoinH).rectTransform;

            Ui.Box("Pill - Lives", rt, 387.99f, 136.92f, 263.51f, 89.16f, Palette.White, 44.58f, 5f);
            Ui.Img("Bubble - Lives", rt, 362.5f, 137.09f, art.hudBubble);
            Ui.Img("Icon / Heart", rt, 391, 160.6f, art.hudHeart);
            Ui.Box("Shape - Circle", rt, 428, 196.59f, 41.3f, 41f, Palette.White, 20.5f, 4f);
            tickets = Ui.Text("Tickets", rt, "5", 448.65f, 202f, 40, TextStyles.Bold, 32, Palette.Ink, 0f, 1f, center: true);
            timer = Ui.Text("Timer", rt, "FULL", 545f, 157.5f, 150, TextStyles.Bold, 48, Palette.Ink, 0f, 1f, center: true);
            var add = Ui.Img("Button - Add Messages", rt, 615.5f, 144.5f, art.hudAdd);
            Ui.MakeButton(add.gameObject, () => messages?.Invoke(), tapSound: false);
        }

        public void BuildFxLayer(RectTransform root) => fx = Ui.Stretch("FX - Coin Claim", root);

        /// <summary>Hiện lại ô xu ở trạng thái nghỉ và dọn xu bay của lượt trước.</summary>
        public void ResetState()
        {
            motion = null;
            for (int i = fx.childCount - 1; i >= 0; i--) Destroy(fx.GetChild(i).gameObject);
            flyers = sparkles = null;
            pill.localScale = Vector3.one; pill.localRotation = Quaternion.identity;
            icon.localScale = Vector3.one; coins.rectTransform.localScale = Vector3.one;
        }

        public void SetInfo(int gold, int ticketCount, string ticketTimer)
        {
            if (motion == null) coins.text = gold.ToString();
            tickets.text = ticketCount.ToString();
            timer.text = ticketTimer;
        }

        // 689:23: OPACITY 0 (0,1 s) → 1 (0,4 s) ease-out; TRANSLATION_Y −140 (0,1 s) → 0 (0,5 s) ease-out-back
        public void PoseEntrance(float t)
        {
            hudGroup.alpha = (float)MotionEasing.EaseOut(Mathf.Clamp01((t - 0.1f) / 0.3f));
            float k = (float)MotionEasing.EaseOutBack(Mathf.Clamp01((t - 0.1f) / 0.4f));
            hud.anchoredPosition = new Vector2(0f, 140f * (1f - k));
        }

        /// <summary>Dựng xu bay từ tâm icon xu trên nút (<paramref name="from"/>) vào ô xu.</summary>
        public CoinClaimMotion Begin(int gold, int startGold, int seed, RectTransform from)
        {
            ResetState();
            var root = (RectTransform)fx.parent;
            Vector3 p = root.InverseTransformPoint(from.TransformPoint(from.rect.center));
            origin = new Vector2(p.x - root.rect.xMin, root.rect.yMax - p.y);
            motion = CoinClaimMotion.Generate(gold, startGold, seed, IconX - origin.x, IconY - origin.y);

            flyers = new Image[motion.CoinCount];
            for (int i = 0; i < flyers.Length; i++)
                flyers[i] = Ui.ImgCentered("FX - Coin " + (i + 1), fx, origin.x, origin.y, coinSprite, CoinW, CoinH);

            sparkles = new Image[motion.Sparkles.Length];
            for (int i = 0; i < sparkles.Length; i++)
            {
                var s = motion.Sparkles[i];
                var sprite = BurstFx.SparkleSprite((float)s.Size, out var size);
                sparkles[i] = Ui.ImgCentered("FX - Sparkle", fx, IconX + (float)s.OffsetX, IconY + (float)s.OffsetY, sprite, size.x, size.y);
            }
            foreach (var g in fx.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
            Pose(0f);
            return motion;
        }

        /// <summary>Đặt tư thế tại t giây kể từ lúc bấm nhận.</summary>
        public void Pose(float t)
        {
            if (motion == null) return;
            for (int i = 0; i < flyers.Length; i++)
            {
                var c = motion.Coins[i];
                var rt = flyers[i].rectTransform;
                rt.anchoredPosition = new Vector2(origin.x + (float)c.X.Sample(t), -(origin.y + (float)c.Y.Sample(t)));
                rt.localScale = Vector3.one * (float)c.Scale.Sample(t);
                rt.localRotation = Quaternion.Euler(0, 0, (float)c.Rotation.Sample(t));
                flyers[i].color = new Color(1, 1, 1, (float)c.Opacity.Sample(t));
            }
            for (int i = 0; i < sparkles.Length; i++)
            {
                var s = motion.Sparkles[i];
                var rt = sparkles[i].rectTransform;
                rt.localScale = Vector3.one * (float)s.Scale.Sample(t);
                rt.localRotation = Quaternion.Euler(0, 0, (float)s.Rotation.Sample(t));
                // trước keyframe đầu track giữ giá trị đầu (0) nên sao ẩn tới lúc nổ
                sparkles[i].color = new Color(1, 1, 1, (float)s.Opacity.Sample(t));
            }
            coins.text = motion.Balance(t, out double textScale).ToString();
            coins.rectTransform.localScale = Vector3.one * (float)textScale;
            icon.localScale = Vector3.one * (float)motion.IconScale.Sample(t);
            pill.localScale = Vector3.one * (float)motion.PillScale.Sample(t);
            pill.localRotation = Quaternion.Euler(0, 0, (float)motion.PillRotation.Sample(t));
        }
    }
}
