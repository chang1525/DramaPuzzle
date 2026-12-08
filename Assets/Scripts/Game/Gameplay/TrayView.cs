using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DramaPuzzle.Game.Board;
using DramaPuzzle.Game.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Gameplay
{
    /// <summary>
    /// Khay Movable chưa đặt (Figma 276:12060…): thẻ 200×224 cách nhau 243, thẻ đầu x=69, nhân vật đứng chạm đáy thẻ.
    /// Cuộn ngang bằng offset của content (DragController quyết định vuốt là cuộn hay kéo).
    /// </summary>
    public sealed class TrayView : MonoBehaviour
    {
        public const float FirstX = 69f, Pitch = 243f, CardW = 200f, CardH = 231f, CardTop = 62f; // CardTop: so với viewport (y=1500)

        [SerializeField] RectTransform viewport;
        [SerializeField] RectTransform content;
        [SerializeField] Sprite cardBackground;
        [SerializeField] ActorVisualSettings actorSettings;

        public sealed class Card
        {
            public string ActorId;
            public RectTransform Root;
            public ActorView Actor;
        }

        readonly List<Card> cards = new List<Card>();
        public IReadOnlyList<Card> Cards => cards;
        public RectTransform Viewport => viewport;
        float scrollX;

        public void Bind(RectTransform vp, RectTransform c, Sprite bg, ActorVisualSettings settings)
        {
            viewport = vp; content = c; cardBackground = bg; actorSettings = settings;
        }

        public void Clear()
        {
            foreach (var c in cards) if (c.Root != null) Destroy(c.Root.gameObject);
            cards.Clear();
            scrollX = 0f;
            ApplyScroll();
        }

        public Card Add(string actorId, Sprite sprite, string displayName, float scale, DramaPuzzle.Game.Content.LevelPackage package = null)
        {
            int i = cards.Count;
            var root = Ui.Rect("Card - " + actorId, content, FirstX + i * Pitch, CardTop, CardW, CardH);
            // bóng đổ dưới thẻ: đo từ ảnh Figma (đen 25%, lệch xuống 8px)
            Ui.Box("Shadow", root, 0, 6 + 8, CardW, 224, new Color(0, 0, 0, 0.25f), 30f);
            Ui.Img("Art - Card Background", root, 0, 6, cardBackground, CardW, 224);
            var actor = ActorView.Create(root, actorSettings, package);
            actor.Setup(actorId, sprite, displayName, scale);
            var ar = actor.Rect;
            ar.anchorMin = ar.anchorMax = new Vector2(0.5f, 0f);
            ar.pivot = new Vector2(0.5f, 0f);
            ar.anchoredPosition = new Vector2(0f, 0f);
            var card = new Card { ActorId = actorId, Root = root, Actor = actor };
            cards.Add(card);
            return card;
        }

        public Card Find(string actorId) => cards.FirstOrDefault(c => c.ActorId == actorId);

        public Card CardAt(Vector2 screen, Camera cam)
        {
            if (!RectTransformUtility.RectangleContainsScreenPoint(viewport, screen, cam)) return null;
            foreach (var c in cards)
                if (RectTransformUtility.RectangleContainsScreenPoint(c.Root, screen, cam)) return c;
            return null;
        }

        public bool Contains(Vector2 screen, Camera cam) => RectTransformUtility.RectangleContainsScreenPoint(viewport, screen, cam);

        public void Remove(string actorId)
        {
            var c = Find(actorId);
            if (c == null) return;
            cards.Remove(c);
            Destroy(c.Root.gameObject);
            for (int i = 0; i < cards.Count; i++) StartCoroutine(Tween.Anchored(cards[i].Root, new Vector2(FirstX + i * Pitch, -CardTop), 0.22f));
            scrollX = Mathf.Clamp(scrollX, 0f, MaxScroll);
            ApplyScroll();
        }

        float ContentWidth => cards.Count == 0 ? 0f : FirstX * 2f + cards.Count * CardW + (cards.Count - 1) * (Pitch - CardW);
        public bool CanScroll => MaxScroll > 1f;
        float MaxScroll =>Mathf.Max(0f, ContentWidth - viewport.rect.width);

        public void ScrollBy(float dx)
        {
            scrollX = Mathf.Clamp(scrollX - dx, 0f, MaxScroll);
            ApplyScroll();
        }

        public IEnumerator ScrollToShow(string actorId)
        {
            var c = Find(actorId);
            if (c == null) yield break;
            int i = cards.IndexOf(c);
            float left = FirstX + i * Pitch, right = left + CardW, w = viewport.rect.width;
            float target = scrollX;
            if (left - scrollX < 0) target = left - FirstX;
            else if (right - scrollX > w) target = right + FirstX - w;
            target = Mathf.Clamp(target, 0f, MaxScroll);
            float from = scrollX;
            yield return Tween.Run(0.25f, k => { scrollX = Mathf.Lerp(from, target, k); ApplyScroll(); });
        }

        void ApplyScroll()
        {
            if (content != null) content.anchoredPosition = new Vector2(-scrollX, 0f);
        }
    }
}
