using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DramaPuzzle.Core.Levels;
using DramaPuzzle.Core.Session;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Gameplay
{
    /// <summary>
    /// Khung Notes (Figma 284:174): hook + clue dạng nhóm chat, clue con hiện khi cha xong (thụt vào),
    /// clue con còn khoá gom thành pill "N MORE NOTES". Chạm tên trong clue → báo NameTapped.
    /// </summary>
    public sealed class NotesPanel : MonoBehaviour, IPointerClickHandler
    {
        public const float Spacing = 16f, PadTop = 49f, PadBottom = 24f;

        [SerializeField] ScrollRect scroll;
        [SerializeField] RectTransform content;
        [SerializeField] RectTransform scrollThumb;
        [SerializeField] float trackHeight = 200f;
        public NoteRow.Sprites sprites = new NoteRow.Sprites();

        public event Action<string, string> NameTapped;
        readonly List<NoteRow> rows = new List<NoteRow>();
        internal IReadOnlyList<NoteRow> Rows => rows;
        internal bool HasOpenChildClue { get; private set; }
        readonly HashSet<string> shownKeys = new HashSet<string>();
        readonly HashSet<string> openedChildIds = new HashSet<string>();
        readonly List<(NoteRow parent, NoteRow child)> replies = new List<(NoteRow parent, NoteRow child)>();
        RectTransform threadLayer;
        NoteRow focusParent;
        Camera uiCam;

        public void Bind(ScrollRect sr, RectTransform c, RectTransform thumb)
        {
            scroll = sr; content = c; scrollThumb = thumb;
        }

        public void ResetShown()
        {
            shownKeys.Clear();
            openedChildIds.Clear();
            if (scroll != null) scroll.verticalNormalizedPosition = 1f; // lượt mới: về đầu danh sách
        }

        static readonly Regex Token = new Regex(@"\{([^{}]+)\}");

        /// <summary>{M01} → tên hồng #E23070 gạch chân trong &lt;link="M01"&gt; để chạm tên tìm nhân vật (GDD §8.4).</summary>
        public static string Linkify(string text, IReadOnlyDictionary<string, string> names) =>
            string.IsNullOrEmpty(text) ? "" : Token.Replace(text, m =>
                names != null && names.TryGetValue(m.Groups[1].Value, out var n) ? $"<link=\"{m.Groups[1].Value}\"><color=#E23070><u>{n}</u></color></link>" : m.Value);

        public void Refresh(LevelSession s, string revealText = null, bool scrollToEnd = false, bool animate = true)
        {
            foreach (var r in rows) if (r != null) Destroy(r.gameObject);
            rows.Clear();
            replies.Clear();
            focusParent = null;
            if (threadLayer != null) Destroy(threadLayer.gameObject);
            HasOpenChildClue = false;
            var level = s.Level;
            var names = s.Names;

            rows.Add(NoteRow.Create(content, "HOOK", NoteStyle.Main, Linkify(level.DramaHook, names), 0, sprites));
            foreach (var root in level.Clues.Where(c => c.ParentId == null)) AddClue(s, root, 0, names, null);
            if (revealText != null) rows.Add(NoteRow.Create(content, "REVEAL", NoteStyle.Main, Linkify(revealText, names), 0, sprites));

            float y = PadTop;
            var newRows = new List<NoteRow>();
            foreach (var r in rows)
            {
                r.Rect.anchoredPosition = new Vector2(25f, -y);
                y += r.Height + Spacing;
                if (shownKeys.Add(r.Key) && animate) newRows.Add(r);
            }
            y = y - Spacing + PadBottom;
            content.sizeDelta = new Vector2(content.sizeDelta.x, y);
            DrawReplyThreads();
            Canvas.ForceUpdateCanvases();
            if (scrollToEnd || focusParent != null)
            {
                scroll.StopMovement();
                float range = Mathf.Max(1f, y - scroll.viewport.rect.height);
                scroll.verticalNormalizedPosition = scrollToEnd ? 0f : Mathf.Clamp01(1f + (focusParent.Rect.anchoredPosition.y + 5f) / range);
            }
            UpdateThumb();
            foreach (var r in newRows) StartCoroutine(PopIn(r));
        }

        void AddClue(LevelSession s, ClueDef clue, int depth, IReadOnlyDictionary<string, string> names, NoteRow parent)
        {
            var state = s.GetClueState(clue.Id);
            if (state == ClueState.Locked) return;
            var row = NoteRow.Create(content, clue.Id + (state == ClueState.Completed ? "+" : ""), state == ClueState.Completed ? NoteStyle.Solved : NoteStyle.Active,
                Linkify(clue.Text, names), depth, sprites);
            rows.Add(row);
            if (parent != null)
            {
                HasOpenChildClue = true;
                replies.Add((parent, row));
                if (openedChildIds.Add(clue.Id) && focusParent == null) focusParent = parent;
            }
            var children = s.Level.Clues.Where(c => c.ParentId == clue.Id).ToList();
            foreach (var child in children) AddClue(s, child, depth + 1, names, row);
            int locked = children.Count(c => s.GetClueState(c.Id) == ClueState.Locked);
            if (locked > 0)
            {
                float up = Spacing + row.Height + row.Avatar.anchoredPosition.y - NoteRow.AvatarSize;
                rows.Add(NoteRow.CreateMorePill(content, clue.Id + "#more" + locked, locked, depth, up, sprites));
            }
        }

        void DrawReplyThreads()
        {
            if (replies.Count == 0) return;
            threadLayer = Ui.Stretch("Reply Threads", content);
            threadLayer.SetAsFirstSibling();
            foreach (var (parent, child) in replies)
            {
                float x = parent.Rect.anchoredPosition.x + parent.Avatar.anchoredPosition.x + NoteRow.AvatarSize / 2f;
                float y = -parent.Rect.anchoredPosition.y - parent.Avatar.anchoredPosition.y + NoteRow.AvatarSize;
                float right = child.Rect.anchoredPosition.x + child.Avatar.anchoredPosition.x;
                float endY = -child.Rect.anchoredPosition.y - child.Avatar.anchoredPosition.y + NoteRow.AvatarSize / 2f;
                NoteRow.DrawThread(threadLayer, x, y, right, endY, sprites.thread);
            }
        }

        IEnumerator PopIn(NoteRow r)
        {
            var g = r.gameObject.AddComponent<CanvasGroup>();
            g.alpha = 0f;
            r.transform.localScale = Vector3.one * 0.96f;
            yield return Tween.Run(0.22f, k => { if (r == null) return; g.alpha = k; r.transform.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, k); });
        }

        void LateUpdate() => UpdateThumb();

        void UpdateThumb()
        {
            if (scrollThumb == null || scroll == null || content == null) return;
            float view = scroll.viewport.rect.height, total = Mathf.Max(content.rect.height, 1f);
            float h = trackHeight * 0.38f;
            float travel = trackHeight - h;
            float pos = total > view ? 1f - scroll.verticalNormalizedPosition : 0f;
            scrollThumb.sizeDelta = new Vector2(scrollThumb.sizeDelta.x, h);
            scrollThumb.anchoredPosition = new Vector2(scrollThumb.anchoredPosition.x, -Mathf.Clamp01(pos) * travel);
        }

        /// <summary>Clue (không phải hook/reveal/pill "N more") nằm dưới điểm chạm — dùng cho Note Help.</summary>
        public string ClueAt(Vector2 screen, Camera cam)
        {
            foreach (var r in rows)
            {
                if (r == null || r.Key == "HOOK" || r.Key == "REVEAL" || r.Key.Contains("#more")) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(r.Rect, screen, cam)) return r.Key;
            }
            return null;
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.dragging) return;
            uiCam = e.pressEventCamera;
            foreach (var r in rows)
            {
                if (r == null || r.Text == null || !r.Text.raycastTarget) continue;
                int link = TMP_TextUtilities.FindIntersectingLink(r.Text, e.position, uiCam);
                if (link < 0) continue;
                NameTapped?.Invoke(r.Text.textInfo.linkInfo[link].GetLinkID(), r.Key);
                return;
            }
        }
    }
}
