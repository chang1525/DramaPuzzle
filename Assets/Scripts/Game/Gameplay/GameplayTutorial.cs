using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DramaPuzzle.Core.Motion;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Gameplay
{
    /// <summary>
    /// Tutorial Level 1 (GDD §8 bảng Intro/tutorial, Figma section `529:2`): chạm tên 1 → nhân vật trong khay nảy →
    /// chạm tên 2 → nhân vật trên scene nảy → kéo nhân vật 1 vào ô → tắt hướng dẫn, người chơi tự làm. Không cho skip.
    /// </summary>
    public sealed partial class GameplayScreen
    {
        const string TutorialLevel = "L001";
        static readonly Regex TokenRx = new Regex(@"\{([^{}]+)\}");

        [SerializeField, HideInInspector] RectTransform tutorialRoot;
        [SerializeField, HideInInspector] TutorialDim tutorialDim;
        [SerializeField, HideInInspector] RectTransform tutorialFocus, tutorialHand, tutorialCoach, tutorialPathRoot;
        [SerializeField, HideInInspector] TextMeshProUGUI tutorialCoachText;
        [SerializeField, HideInInspector] Image tutorialGhost;
        Coroutine tutorialRun;
        string tutorialTapped;
        bool tutorialStartedThisSession;

        public bool TutorialActive => tutorialRun != null;

        void BuildTutorial(RectTransform root)
        {
            tutorialRoot = Ui.Rect("Tutorial", root, 0f, 0f, 1080f, 2340f);
            tutorialRoot.gameObject.AddComponent<CanvasRenderer>();
            tutorialDim = tutorialRoot.gameObject.AddComponent<TutorialDim>();
            tutorialDim.space = tutorialRoot;
            tutorialDim.color = Palette.WithAlpha(Palette.Overlay, 0.75f);   // Figma 530:541: #1F1214, 75 %
            tutorialPathRoot = Ui.Rect("Tutorial / Drag Path", tutorialRoot, 0f, 0f, 1080f, 2340f);
            tutorialGhost = Ui.Img("Tutorial / Ghost", tutorialRoot, 0f, 0f, null, 154f, 230f);
            tutorialGhost.preserveAspect = true;
            tutorialGhost.color = new Color(1f, 1f, 1f, 0.55f);
            tutorialFocus = Ui.Rect("Tutorial / Target Focus", tutorialRoot, 0f, 0f, 128f, 58f);
            tutorialCoach = Ui.Rect("Tutorial / Coach Card", tutorialRoot, 90f, 1250f, 900f, 108f);
            Ui.Box("Background", tutorialCoach, 0f, 0f, 900f, 108f, Palette.White, 48f, 6f);
            tutorialCoachText = Ui.Text("Title", tutorialCoach, "TAP A NAME", 450f, 28f, 840f, TextStyles.Bold, 50f, Palette.Hot, 0f, 1.05f, center: true);
            tutorialCoachText.textWrappingMode = TextWrappingModes.NoWrap;
            tutorialHand = Ui.Img("Tutorial / Hand", tutorialRoot, 0f, 0f, art.tutorialHand, 93f, 135f).rectTransform;
            tutorialRoot.gameObject.SetActive(false);
        }

        /// <summary>Gọi khi mở khoá input lần đầu của lượt: L001 chưa thắng lần nào và chưa đặt ai → chạy tutorial.</summary>
        void StartTutorialIfNeeded()
        {
            if (tutorialStartedThisSession || tutorialRoot == null || level == null || session == null) return;
            if (level.Id != TutorialLevel || wallet == null || wallet.Profile.Completed.Contains(TutorialLevel)) return;
            if (level.Movables.Any(m => session.IsPlaced(m.Id))) return;
            tutorialStartedThisSession = true;
            tutorialRun = StartCoroutine(RunTutorial());
        }

        void StopTutorial()
        {
            if (tutorialRun != null) StopCoroutine(tutorialRun);
            tutorialRun = null;
            tutorialTapped = null;
            if (drag != null) drag.CanDragActor = _ => true;
            if (tutorialRoot != null) tutorialRoot.gameObject.SetActive(false);
        }

        void TutorialNameTapped(string actorId, string clueId) { if (tutorialRun != null) tutorialTapped = actorId; }

        IEnumerator RunTutorial()
        {
            // Clue đầu tiên có ≥ 2 tên, tên đầu là nhân vật còn trong khay (L001: "{M01} was filming {M02}'s speech…").
            string first = null, second = null;
            foreach (var clue in level.Clues)
            {
                var ids = TokenRx.Matches(clue.Text ?? "").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToList();
                if (ids.Count < 2) continue;
                if (!level.Movables.Any(m => m.Id == ids[0]) || session.IsPlaced(ids[0])) continue;
                first = ids[0]; second = ids[1];
                break;
            }
            if (first == null) { tutorialRun = null; yield break; }

            drag.CanDragActor = _ => false;
            tutorialRoot.gameObject.SetActive(true);
            Track("tutorial_begin", ("tutorial_id", "l001_basics"));
            tutorialRoot.SetSiblingIndex(dragLayer.GetSiblingIndex());   // dưới lớp kéo (bóng ma khi kéo vẫn nổi trên dim)
            yield return null;   // chờ notes dựng xong để đo vị trí chữ

            // 01 · chạm tên 1 — 02 · chạm tên 2. Nhân vật vừa chạm nảy (530:557) và được khoét sáng viền mềm, giữ sáng tới bước kéo.
            var lit = new List<string>();
            foreach (var target in new[] { first, second })
            {
                tutorialTapped = null;
                while (tutorialTapped != target)
                {
                    var link = LinkRect(target, first, second);
                    var row = RowRect(first, second);
                    if (link.HasValue && row.HasValue)
                    {
                        var focus = Pad(link.Value, 12f, 8f);
                        tutorialDim.SetHoles(new[] { Pad(row.Value, 18f, 14f) }, new[] { focus }, LitRects(lit));
                        PlaceDashed(tutorialFocus, focus);
                        PoseHandTap(focus, Time.unscaledTime);
                    }
                    ShowCoach("TAP A NAME", 90f, 1250f, 900f, 108f);
                    SetDragGuide(false);
                    yield return null;
                }
                lit.Add(target);
                Track("tutorial_step", ("tutorial_id", "l001_basics"), ("step", lit.Count), ("action", "tap_name"), ("character_id", target));
            }
            // chờ nhân vật 2 nảy xong (1.6 s) — vẫn giữ hàng clue và 2 nhân vật sáng
            tutorialFocus.gameObject.SetActive(false);
            tutorialHand.gameObject.SetActive(false);
            tutorialCoach.gameObject.SetActive(false);
            for (float w = 0f; w < 1.6f; w += Time.unscaledDeltaTime)
            {
                var row = RowRect(first, second);
                tutorialDim.SetHoles(row.HasValue ? new[] { Pad(row.Value, 18f, 14f) } : new Rect[0], new Rect[0], LitRects(lit));
                yield return null;
            }
            tutorialFocus.gameObject.SetActive(true);
            tutorialHand.gameObject.SetActive(true);
            tutorialCoach.gameObject.SetActive(true);

            // 04 · kéo nhân vật 1 vào ô
            if (tray.Find(first) != null) yield return tray.ScrollToShow(first);
            drag.CanDragActor = id => id == first;
            float t0 = Time.unscaledTime;
            while (!session.IsPlaced(first))
            {
                bool dragging = drag.IsDragging;
                var card = tray.Find(first);
                if (card != null && !dragging)
                {
                    var cardRect = Pad(FigmaRect(card.Root != null ? card.Root : card.Actor.Rect), 8f, 8f);
                    var slotCenter = FigmaPoint(board.BoardToWorld(session.SlotOf(first)));
                    var slotRect = new Rect(slotCenter.x - 140f, slotCenter.y - 190f, 280f, 310f);   // Figma 530:2199
                    tutorialDim.SetHoles(new[] { cardRect, slotRect }, new Rect[0]);
                    PlaceDashed(tutorialFocus, slotRect);
                    var a = new Vector2(cardRect.center.x, cardRect.yMin + 20f);
                    var b = new Vector2(slotRect.center.x, slotRect.center.y + 40f);
                    var c = new Vector2(Mathf.Min(a.x, b.x) - 60f, (a.y + b.y) * 0.5f + 120f);
                    DrawPath(a, c, b);
                    tutorialGhost.sprite = card.Actor.Sprite;
                    Ui.Place(tutorialGhost.rectTransform, slotCenter.x - 77f, slotCenter.y - 140f, 154f, 230f);
                    PoseHandDrag(a, c, b, Time.unscaledTime - t0);
                    ShowCoach("DRAG & DROP", 226f, 1281f, 805f, 96f);
                }
                SetDragGuide(!dragging && card != null);
                tutorialRoot.gameObject.SetActive(!dragging);
                yield return null;
            }
            Track("tutorial_step", ("tutorial_id", "l001_basics"), ("step", 3), ("action", "place_correct"), ("character_id", first));
            Track("tutorial_complete", ("tutorial_id", "l001_basics"));
            // 05 · đặt xong: tắt hướng dẫn, người chơi tự làm tiếp
            tutorialRun = null;
            StopTutorial();
        }

        void SetDragGuide(bool on)
        {
            tutorialPathRoot.gameObject.SetActive(on);
            tutorialGhost.gameObject.SetActive(on);
        }

        void ShowCoach(string text, float x, float y, float w, float h)
        {
            if (tutorialCoachText.text != text) tutorialCoachText.text = text;
            Ui.Place(tutorialCoach, x, y, w, h);
            var bg = tutorialCoach.GetChild(0) as RectTransform;
            bg.sizeDelta = new Vector2(w, h);
            Ui.Place(tutorialCoachText.rectTransform, 30f, (h - 50f * 1.05f) / 2f, w - 60f, 50f * 1.05f);
        }

        // ------------------------------------------------------------------ Bàn tay
        void PoseHandTap(Rect focus, float time)
        {
            // Figma 530:552: tay đặt dưới-phải tâm chữ (lệch +42, +34 so với góc focus 128×58); nhấn nhẹ chu kỳ 1 s
            float k = Mathf.Repeat(time, 1f);
            float press = k < 0.25f ? (float)MotionEasing.EaseInOut(k / 0.25f) : k < 0.5f ? 1f - (float)MotionEasing.EaseInOut((k - 0.25f) / 0.25f) : 0f;
            Ui.Place(tutorialHand, focus.x + focus.width * 0.33f, focus.y + focus.height * 0.58f - 10f * press, 93f, 135f);
            tutorialHand.localScale = Vector3.one * (1f - 0.08f * press);
        }

        void PoseHandDrag(Vector2 a, Vector2 c, Vector2 b, float time)
        {
            // đi từ khay tới ô theo đường cong 1.2 s, dừng 0.4 s, lặp
            float k = Mathf.Repeat(time, 1.8f);
            float u = k < 0.2f ? 0f : k > 1.4f ? 1f : (float)MotionEasing.EaseInOut((k - 0.2f) / 1.2f);
            var p = Bezier(a, c, b, u);
            Ui.Place(tutorialHand, p.x - 30f, p.y - 10f, 93f, 135f);
            tutorialHand.localScale = Vector3.one;
            tutorialGhost.color = new Color(1f, 1f, 1f, 0.35f + 0.25f * u);
        }

        static Vector2 Bezier(Vector2 a, Vector2 c, Vector2 b, float u) => (1 - u) * (1 - u) * a + 2 * (1 - u) * u * c + u * u * b;

        readonly List<RectTransform> pathDots = new List<RectTransform>();

        void DrawPath(Vector2 a, Vector2 c, Vector2 b)
        {
            // Figma 530:2200: nét đứt vàng #FFFB7C dày ~8 px
            const int n = 26;
            while (pathDots.Count < n) pathDots.Add(Ui.Box("Dash", tutorialPathRoot, 0f, 0f, 22f, 8f, Palette.Lemon, 4f).rectTransform);
            for (int i = 0; i < n; i++)
            {
                float u = (i + 0.5f) / n;
                var p = Bezier(a, c, b, u);
                var d = Bezier(a, c, b, Mathf.Min(1f, u + 0.01f)) - Bezier(a, c, b, Mathf.Max(0f, u - 0.01f));
                var rt = pathDots[i];
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(p.x, -p.y);
                rt.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }
        }

        readonly List<RectTransform> focusDashes = new List<RectTransform>();

        /// <summary>Khung nét đứt vàng 8 px (Figma Target Focus: border-8 dashed #FFFB7C, bo 18).</summary>
        void PlaceDashed(RectTransform holder, Rect r)
        {
            Ui.Place(holder, r.x, r.y, r.width, r.height);
            const float dash = 22f, gap = 12f, th = 8f;
            int idx = 0;
            void Seg(float x, float y, float w, float h)
            {
                if (idx >= focusDashes.Count) focusDashes.Add(Ui.Box("Dash", holder, 0f, 0f, 1f, 1f, Palette.Lemon, 3f).rectTransform);
                var d = focusDashes[idx++];
                d.gameObject.SetActive(true);
                Ui.Place(d, x, y, w, h);
                d.localRotation = Quaternion.identity;
            }
            for (float x = 0f; x < r.width; x += dash + gap) { float w = Mathf.Min(dash, r.width - x); Seg(x, 0f, w, th); Seg(x, r.height - th, w, th); }
            for (float y = dash + gap; y < r.height - th; y += dash + gap) { float h = Mathf.Min(dash, r.height - th - y); Seg(0f, y, th, h); Seg(r.width - th, y, th, h); }
            for (int i = idx; i < focusDashes.Count; i++) focusDashes[i].gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ Đo vị trí (toạ độ Figma 1080×2340, y xuống)
        Vector2 FigmaPoint(Vector3 world)
        {
            var l = tutorialRoot.InverseTransformPoint(world);
            return new Vector2(l.x, -l.y);
        }

        Rect FigmaRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            Vector2 a = FigmaPoint(c[1]), b = FigmaPoint(c[3]);   // trên-trái, dưới-phải
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        /// <summary>Vùng sáng quanh nhân vật đã chạm: thẻ trong khay (box 200×230 như `530:721`) hoặc nhân vật trên board.</summary>
        List<Rect> LitRects(List<string> ids)
        {
            var list = new List<Rect>();
            foreach (var id in ids)
            {
                var card = tray.Find(id);
                if (card != null) { list.Add(Pad(FigmaRect(card.Root != null ? card.Root : card.Actor.Rect), 10f, 10f)); continue; }
                var view = board.Find(id);
                if (view == null) continue;
                var r = FigmaRect(view.Rect);
                list.Add(new Rect(r.center.x - r.width * 0.5f / Mathf.Max(0.5f, view.Rect.localScale.x) - 20f, r.yMin - 34f, r.width / Mathf.Max(0.5f, view.Rect.localScale.x) + 40f, r.height + 54f));
            }
            return list;
        }

        static Rect Pad(Rect r, float px, float py) => new Rect(r.x - px, r.y - py, r.width + 2 * px, r.height + 2 * py);

        TMP_Text ClueText(string first, string second)
        {
            foreach (var t in notes.GetComponentsInChildren<TMP_Text>())
            {
                var info = t.textInfo;
                if (info == null || info.linkCount < 2) continue;
                bool a = false, b = false;
                for (int i = 0; i < info.linkCount; i++)
                {
                    var id = info.linkInfo[i].GetLinkID();
                    a |= id == first; b |= id == second;
                }
                if (a && b) return t;
            }
            return null;
        }

        Rect? RowRect(string first, string second)
        {
            var t = ClueText(first, second);
            if (t == null) return null;
            var bubble = t.transform.parent as RectTransform;
            return FigmaRect(bubble != null ? bubble : t.rectTransform);
        }

        Rect? LinkRect(string target, string first, string second)
        {
            var t = ClueText(first, second);
            if (t == null) return null;
            var info = t.textInfo;
            for (int i = 0; i < info.linkCount; i++)
            {
                var l = info.linkInfo[i];
                if (l.GetLinkID() != target) continue;
                float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
                for (int k = 0; k < l.linkTextLength; k++)
                {
                    var ch = info.characterInfo[l.linkTextfirstCharacterIndex + k];
                    if (!ch.isVisible) continue;
                    var bl = FigmaPoint(t.transform.TransformPoint(ch.bottomLeft));
                    var tr = FigmaPoint(t.transform.TransformPoint(ch.topRight));
                    xMin = Mathf.Min(xMin, bl.x, tr.x); xMax = Mathf.Max(xMax, bl.x, tr.x);
                    yMin = Mathf.Min(yMin, bl.y, tr.y); yMax = Mathf.Max(yMax, bl.y, tr.y);
                }
                if (xMin < xMax) return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            }
            return null;
        }
    }
}
