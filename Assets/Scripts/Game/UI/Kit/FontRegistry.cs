using TMPro;
using UnityEngine;

namespace DramaPuzzle.Game.UI.Kit
{
    /// <summary>Font dùng cho UI (Assets/Resources/FontRegistry.asset).</summary>
    [CreateAssetMenu(menuName = "Drama Puzzle/Font Registry")]
    public sealed class FontRegistry : ScriptableObject
    {
        public TMP_FontAsset bold;      // Fredoka 700
        public TMP_FontAsset semiBold;  // Fredoka 600
        public TMP_FontAsset nunitoBold;       // Nunito 700 — chữ phụ (vd NOT ENOUGH COINS)
        public TMP_FontAsset nunitoExtraBold;  // Nunito 800 — tên nhân vật trên board
    }
}
