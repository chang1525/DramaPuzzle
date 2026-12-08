using UnityEngine;

namespace DramaPuzzle.Game.UI.Kit
{
    /// <summary>Biến màu "Bubble Gossip" trên Figma (get_variable_defs, Gameplay 238:616).</summary>
    public static class Palette
    {
        public static readonly Color White = Hex(0xFFFFFF);
        public static readonly Color Cream = Hex(0xFFF7ED);      // bg-cream
        public static readonly Color Tray = Hex(0xFFF8EF);       // color/tray
        public static readonly Color Ink = Hex(0x563836);        // bg-ink
        public static readonly Color InkFaint = Hex(0x937E7B);   // color/ink-faint
        public static readonly Color Lilac = Hex(0xEEE6FF);      // bg-lilac
        public static readonly Color Lavender = Hex(0xC9B4F9);   // bg-lavender
        public static readonly Color SkySoft = Hex(0xB0D8F8);    // color/sky-soft
        public static readonly Color Hot = Hex(0xE23070);        // bg-hot
        public static readonly Color Pink = Hex(0xFFB5D8);       // bg-pink
        public static readonly Color Lime = Hex(0xC8F06E);       // bg-lime
        public static readonly Color Gold = Hex(0xFFCF4A);       // bg-gold
        public static readonly Color Lemon = Hex(0xFFFB7C);      // bg-lemon
        public static readonly Color Overlay = Hex(0x1F1214);    // color/overlay
        public static readonly Color NameOnBoard = Hex(0x563F42);
        public static readonly Color NotEnough = Hex(0x7A605C);  // đo từ ảnh Out of Lives · Coins=Low

        public static Color Hex(uint rgb, float a = 1f) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);

        public static Color WithAlpha(Color c, float a) { c.a = a; return c; }
    }
}
