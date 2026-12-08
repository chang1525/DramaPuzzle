using UnityEngine;

namespace DramaPuzzle.Game.UI.Kit
{
    /// <summary>PNG export từ Figma (scale 1, đúng px khung 1080×2340) dùng cho Gameplay và popup.</summary>
    [CreateAssetMenu(menuName = "Drama Puzzle/Gameplay Art")]
    public sealed class GameplayArt : ScriptableObject
    {
        [Header("Gameplay 238:616")]
        public Sprite heartFull, heartEmpty, iconHome, iconNoteHint, iconRevealHint, buttonAds;
        public Sprite adsTile, adsSign, adsLabel;
        [Header("Tutorial 529:2")]
        public Sprite tutorialHand;
        public Sprite tailPink, tailWhite, tailLilac, iconCheck, iconLock, noteThread, cardBackground;
        [Tooltip("Hình '?' báo slot còn trống khi kéo (Figma 276:11877 Prop - Mystery)")] public Sprite slotMystery;
        [Header("Popup")]
        public Sprite avatarGirl, iconVerified, iconLike, iconLiked, iconComment, iconShare;
        public Sprite videoAdTilted, badgeX2, decoOmg, iconClose, brokenHeart, iconHeartSmall, iconVideoAd, coinFace;
        public Sprite hudCoin, hudBubble, hudHeart, hudAdd;
        [Tooltip("Hai nửa tim vỡ (Out of Lives 327:27 / 327:31) — đã cắt từ broken_heart.png, giữ nguyên highlight")] public Sprite brokenHalfLeft, brokenHalfRight, brokenHalfLeftRed, brokenHalfRightRed;
        [Tooltip("Quit: bong bóng tin nhắn (không tim) + hai nửa tim (325:5434 / 325:5438) vẽ lại từ SVG Figma, xoay ±9° đã nướng sẵn")] public Sprite quitBubble, quitHalfLeft, quitHalfRight;
        [Header("Motion / Feel §8.5")]
        [Tooltip("Assets/Content/Motion/motion_spec.json — keyframe Figma, đọc bởi MotionLibrary")] public TextAsset motionSpec;
        [Tooltip("Mặt mếu Feel 02: face_cry_sparkle, face_shock, face_ugly_cry (bản không viền, frame 544:2)")] public Sprite[] sadFaces;
        [Tooltip("6 tim bay (FX - Heart 470:21…470:126), kích thước tăng dần, @2x")] public Sprite[] fxHearts;
    }
}
