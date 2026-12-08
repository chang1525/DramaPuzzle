using TMPro;
using UnityEngine;

namespace DramaPuzzle.Game.Board
{
    /// <summary>Vị trí chữ tên trên khung bảng tên có sẵn ở đáy sprite (đơn vị = pixel sprite, trước khi nhân scale).</summary>
    [CreateAssetMenu(menuName = "Drama Puzzle/Actor Visual Settings")]
    public sealed class ActorVisualSettings : ScriptableObject
    {
        public float nameplateCenterFromBottom = 22f;
        public float nameplateWidth = 136f;
        public float nameplateHeight = 34f;
        public float fontSize = 22f;
        public Color nameColor = new Color32(0x56, 0x38, 0x36, 0xFF);
        public TMP_FontAsset font; // null = font mặc định TMP cho tới khi có Fredoka

        static ActorVisualSettings fallback;
        /// <summary>Assets/Resources/ActorVisualSettings.asset nếu có, không thì giá trị mặc định.</summary>
        public static ActorVisualSettings Default
        {
            get
            {
                if (fallback != null) return fallback;
                fallback = Resources.Load<ActorVisualSettings>("ActorVisualSettings");
                return fallback != null ? fallback : (fallback = CreateInstance<ActorVisualSettings>());
            }
        }
    }
}
