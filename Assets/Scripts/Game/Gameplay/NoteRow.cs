using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Gameplay
{
    public enum NoteStyle { Main, Active, Solved }

    /// <summary>
    /// Một tin trong nhóm chat Notes (Figma 284:186/187/188). Bong bóng cao theo số dòng chữ;
    /// đuôi và tâm avatar luôn ở 2/3 chiều cao bong bóng (thiết kế §5.7) nên mũi đuôi chĩa đúng tâm tròn.
    /// </summary>
    public sealed class NoteRow : MonoBehaviour
    {
        // Số đo Figma (px) tính từ mép trái hàng (x=49 trên frame)
        public const float RowWidth = 955f, AvatarSize = 54f, BubbleX = 76f, TextInset = 28f, TextTop = 16f, TextBottom = 18f;
        public const float TailCenterX = 71f, FontSize = 40f, Leading = 1.25f, IndentPerLevel = 64f;

        public RectTransform Rect => (RectTransform)transform;
        public TextMeshProUGUI Text { get; private set; }
        public string Key { get; private set; }
        public float Height { get; private set; }
        internal NoteStyle Style { get; private set; }
        internal Color BubbleFill { get; private set; }
        internal RectTransform Avatar { get; private set; }
        internal RectTransform Bubble { get; private set; }
        internal RectTransform Surface { get; private set; }
        internal RectTransform Tail { get; private set; }

        public static NoteRow Create(Transform parent, string key, NoteStyle style, string richText, int depth, Sprites s)
        {
            float indent = depth * IndentPerLevel;
            float bubbleW = RowWidth - BubbleX - indent;
            float textW = bubbleW - TextInset * 2f;

            var rt = Ui.Rect("Note " + key, parent, 0, 0, RowWidth, 100);
            var row = rt.gameObject.AddComponent<NoteRow>();
            row.Key = key;
            row.Style = style;

            Color bubbleFill = style == NoteStyle.Main ? Palette.Pink : style == NoteStyle.Solved ? Palette.Lilac : Palette.White;
            Color avatarFill = style == NoteStyle.Main ? Palette.Hot : style == NoteStyle.Solved ? Palette.Lime : Palette.Lavender;
            Sprite tail = style == NoteStyle.Main ? s.tailPink : style == NoteStyle.Solved ? s.tailLilac : s.tailWhite;
            row.BubbleFill = bubbleFill;

            // Chữ trước để đo số dòng
            float tailWidth = tail != null ? tail.rect.width : 10f;
            float bubbleInset = BubbleX - TailCenterX + tailWidth / 2f;
            row.Bubble = Ui.Rect("Bubble", rt, indent + BubbleX - bubbleInset, 0, bubbleW + bubbleInset, 100);
            var bubble = Ui.Box("Surface", row.Bubble, bubbleInset, 0, bubbleW, 100, bubbleFill, 22f, 4f);
            row.Surface = bubble.rectTransform;
            var text = Ui.Text("Text", row.Bubble, richText, bubbleInset + TextInset, TextTop, textW, TextStyles.SemiBold, FontSize,
                style == NoteStyle.Solved ? Palette.InkFaint : Palette.Ink, 0f, Leading);
            if (style == NoteStyle.Solved) text.fontStyle = FontStyles.Strikethrough;
            text.raycastTarget = style != NoteStyle.Solved;
            text.ForceMeshUpdate();
            int lines = Mathf.Max(1, text.textInfo.lineCount);
            float textH = lines * FontSize * Leading;
            float h = TextTop + textH + (depth == 0 ? TextBottom : TextBottom - 2f);
            row.Bubble.sizeDelta = new Vector2(bubbleW + bubbleInset, h);
            row.Surface.sizeDelta = new Vector2(bubbleW, h);
            var tr = text.rectTransform;
            tr.sizeDelta = new Vector2(textW, textH - TextStyles.TopOffset(text.font, FontSize, Leading));

            float anchorY = depth == 0 ? h * 2f / 3f : h / 2f;
            var avatar = Ui.Box("Avatar", rt, indent, anchorY - AvatarSize / 2f, AvatarSize, AvatarSize, avatarFill, AvatarSize / 2f, 4f);
            row.Avatar = avatar.rectTransform;
            avatar.transform.SetAsFirstSibling();
            if (style == NoteStyle.Solved)
            {
                var chk = Ui.Img("Icon - Check", avatar.transform, 0, 0, s.check);
                Center(chk.rectTransform, AvatarSize / 2f, AvatarSize / 2f);
            }
            else
            {
                Ui.Text("Glyph", avatar.transform, style == NoteStyle.Main ? "!" : "?", AvatarSize / 2f, 8.5f, AvatarSize,
                    TextStyles.Bold, 34f, Palette.White, 2.5f, 1.1f, center: true);
            }
            var tailImg = Ui.Img("Tail", row.Bubble, 0, 0, tail);
            row.Tail = tailImg.rectTransform;
            Center(row.Tail, tailWidth / 2f, anchorY);

            rt.sizeDelta = new Vector2(RowWidth, h);
            row.Text = text;
            row.Height = h;
            return row;
        }

        /// <summary>Pill "N MORE NOTES" + đường nối từ avatar note cha (Figma Idle 238:1464, đo theo ảnh).</summary>
        public static NoteRow CreateMorePill(Transform parent, string key, int count, int depth, float parentAnchorY, Sprites s)
        {
            float indent = depth * IndentPerLevel;
            const float pillH = 66f, pillX = 95f;
            var rt = Ui.Rect("More " + key, parent, 0, 0, RowWidth, pillH);
            var row = rt.gameObject.AddComponent<NoteRow>();
            row.Key = key;
            DrawThread(rt, indent + AvatarSize / 2f, -parentAnchorY, indent + pillX, pillH / 2f, s.thread);
            var pill = Ui.Box("Pill", rt, indent + pillX, 0, 321.356f, pillH, Palette.Lilac, pillH / 2f, 3f);
            float textX = 24f;
            if (s.lockIcon != null)
            {
                Ui.Img("Lock", pill.transform, 25f, 13f, s.lockIcon, 34.356f, 38f);
                textX = 64.36f;
            }
            var t = Ui.Text("Label", pill.transform, $"{count} MORE NOTES", textX, 13.5f, 245f, TextStyles.Bold, 34f, Palette.NotEnough, 0f, 1.1f);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            row.Height = pillH;
            return row;
        }

        internal static void DrawThread(RectTransform parent, float x, float top, float endX, float endY, Sprite sprite)
        {
            if (sprite != null)
            {
                var thread = Ui.Img("Thread", parent, x - 2.25f, top, sprite, endX - x + 4.25f, endY - top + 2.5f);
                thread.type = Image.Type.Sliced;
                return;
            }
            Ui.Box("Thread Stem", parent, x - 2f, top, 4f, endY - top + 2f, Palette.Lavender, 2f);
            Ui.Box("Thread Tip", parent, x - 2f, endY - 2f, endX - x + 2f, 4f, Palette.Lavender, 2f);
        }

        static void Center(RectTransform r, float cx, float cy)
        {
            r.anchoredPosition = new Vector2(cx - r.sizeDelta.x / 2f, -(cy - r.sizeDelta.y / 2f));
        }

        [System.Serializable]
        public sealed class Sprites
        {
            public Sprite tailPink, tailWhite, tailLilac, check, lockIcon, thread;
        }
    }
}
