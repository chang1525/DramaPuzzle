using System.Collections;
using DramaPuzzle.Core.Economy;
using DramaPuzzle.Core.Motion;
using DramaPuzzle.Core.Session;
using DramaPuzzle.Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Gameplay
{
    /// <summary>
    /// Tutorial Level 3 · Free Hints (GDD §8 bảng Intro/tutorial, Figma section `244:19894`):
    /// 01 popup "FREE HINTS UNLOCKED!" (3 lượt mỗi loại, CLAIM!) → 02 khoét 2 nút Help + coach "TRY YOUR FREE HINTS" →
    /// 03 Auto Place: khoét 1 ô trống, "Tap an empty spot to fill it!" / 04 Clue Help: khoét Notes + khung clue, "Tap a clue…".
    /// Mỗi loại chỉ hướng dẫn tới khi dùng thành công một lần; đóng X thì lần bấm sau vẫn hướng dẫn lại. Chỉ chạy khi L003 chưa thắng.
    /// </summary>
    public sealed partial class GameplayScreen
    {
        const string HintTutorialLevel = "L003";
        static readonly Color InkSoft = Palette.Hex(0x7A605C);

        RectTransform hintClaim, hintCoach;
        TextMeshProUGUI hintCoachTitle, hintCoachBody;
        Coroutine hintGuideRun;
        readonly bool[] hintGuideDone = new bool[2];   // [Character, Note]
        bool hintTutorialStarted, hintClaimed, hintsJustGranted;
        HintType? hintGuiding;

        public bool HintTutorialActive => hintGuideRun != null || (hintClaim != null && hintClaim.gameObject.activeSelf);

        void BuildHintTutorial()
        {
            // Popup 284:537 (khung Figma tuyệt đối 1080×2340)
            hintClaim = Ui.Rect("Tutorial / Free Hints Unlocked", tutorialRoot, 0f, 0f, 1080f, 2340f);
            var panel = Ui.Rect("Popup", hintClaim, 0f, 0f, 1080f, 2340f);
            Ui.Box("Art - Panel", panel, 150f, 760f, 780f, 860f, Palette.Cream, 56f, 6f);
            Ui.Box("Popup Header", panel, 173f, 714.5f, 734f, 121f, Palette.Lime, 60.5f, 6f, 9f, 0.16f);
            Ui.Text("Title", panel, "FREE HINTS UNLOCKED!", 540f, 744.5f, 734f, TextStyles.Bold, 54f, Palette.White, 5f, 1.05f, center: true)
                .textWrappingMode = TextWrappingModes.NoWrap;
            Ui.Text("Text - Subtitle", panel, $"You've got {EconomyConfig.HintUnlockGift} of each hint!", 540f, 880f, 780f, TextStyles.SemiBold, 40f, Palette.Ink, 0f, 1.25f, center: true);
            HintCard(panel, 210f, art.iconRevealHint, "AUTO PLACE", "Fill one empty spot.");
            HintCard(panel, 570f, art.iconNoteHint, "CLUE HELP", "Fill a whole clue.");
            var claim = Ui.Box("Button - CLAIM!", panel, 360f, 1390f, 360f, 112f, Palette.Lime, 56f, 5f, 9f, 0.16f);
            Ui.Text("Label", claim.transform, "CLAIM!", 180f, 27.5f, 360f, TextStyles.Bold, 54.58f, Palette.White, 3.5f, 1.05f, center: true)
                .textWrappingMode = TextWrappingModes.NoWrap;
            Ui.MakeButton(claim.gameObject, OnHintClaim);
            IdlePulse.Attach(Tween.CenterPivot(claim.rectTransform).gameObject, IdlePulse.Primary);
            hintClaim.gameObject.SetActive(false);

            // Coach card 284:629 / 284:712 / 284:795: nền trắng 900×240 viền 6 bo 48, tiêu đề hồng Bold 50, thân SemiBold 46, nút X hồng 96
            hintCoach = Ui.Rect("Tutorial / Coach Card (L03)", tutorialRoot, 90f, 1000f, 950f, 290f);
            Ui.Box("Background", hintCoach, 0f, 50f, 900f, 240f, Palette.White, 48f, 6f);
            hintCoachTitle = Ui.Text("Title", hintCoach, "", 48f, 86f, 760f, TextStyles.Bold, 50f, Palette.Hot, 0f, 1.05f);
            hintCoachBody = Ui.Text("Body", hintCoach, "", 48f, 170f, 760f, TextStyles.SemiBold, 46f, Palette.Ink, 0f, 1.25f);
            var close = Ui.Rect("Button - Close", hintCoach, 806f, 0f, 144f, 144f);
            var closeBg = Ui.Box("Background", close, 24f, 24f, 96f, 96f, Palette.Hot, 48f, 5f, 9f, 0.18f);
            var x = Ui.ImgCentered("Icon - Close", closeBg.transform, 48f, 48f, art.iconClose, 44f, 44f);
            x.preserveAspect = true;
            Ui.MakeButton(close.gameObject, () => StopHintGuide(closedByX: true), true, new[] { closeBg.rectTransform });
            hintCoach.gameObject.SetActive(false);
        }

        void HintCard(RectTransform root, float x, Sprite icon, string title, string body)
        {
            Ui.Box("Card - Hint", root, x, 960f, 300f, 340f, Palette.White, 44f, 5f);
            var slot = Ui.Box("Slot", root, x + 60f, 990f, 180f, 180f, Palette.Lilac, 40f, 4f);
            var img = Ui.ImgCentered("Icon", slot.transform, 90f, 90f, icon, 132f, 132f);
            img.preserveAspect = true;
            Ui.Text("Title", root, title, x + 150f, 1188f, 300f, TextStyles.Bold, 36f, Palette.Ink, 0f, 1.1f, center: true).textWrappingMode = TextWrappingModes.NoWrap;
            Ui.Text("Body", root, body, x + 150f, 1239.5f, 300f, TextStyles.Bold, 29f, InkSoft, 0f, 1f, center: true).textWrappingMode = TextWrappingModes.NoWrap;
            var tag = Ui.Box("Tag - Free", root, x + 78.5f, 940f, 174f, 53f, Palette.Hot, 24f, 4f);
            Ui.Text("Label", tag.transform, $"FREE ×{EconomyConfig.HintUnlockGift}", 87f, 8f, 174f, TextStyles.Bold, 35f, Palette.White, 2.5f, 1f, center: true)
                .textWrappingMode = TextWrappingModes.NoWrap;
        }

        /// <summary>Gọi cùng lúc với tutorial L01 (khi mở khoá input lần đầu của lượt).</summary>
        void StartHintTutorialIfNeeded()
        {
            if (hintTutorialStarted || hintClaim == null || level == null || session == null || wallet == null) return;
            if (level.Id != HintTutorialLevel || wallet.Profile.Completed.Contains(HintTutorialLevel)) return;
            hintTutorialStarted = true;
            hintGuideDone[0] = hintGuideDone[1] = false;
            // Vào lại L003 (chưa thắng) sau lần tặng: không hiện lại popup Claim, chỉ hướng dẫn khi bấm Help (bước 03/04)
            if (!hintsJustGranted) { hintClaimed = true; return; }
            hintClaimed = false;
            tutorialRoot.gameObject.SetActive(true);
            tutorialRoot.SetAsLastSibling();
            SetDragGuide(false);
            tutorialFocus.gameObject.SetActive(false);
            tutorialCoach.gameObject.SetActive(false);
            tutorialHand.gameObject.SetActive(false);
            hintCoach.gameObject.SetActive(false);
            tutorialDim.SetHoles(new Rect[0], new Rect[0]);
            hintClaim.gameObject.SetActive(true);
            Track("tutorial_begin", ("tutorial_id", "l003_help"));
            StartCoroutine(PopIn(hintClaim.GetChild(0) as RectTransform));
            Debug.Log("[Tutorial L03] Free Hints Unlocked");
        }

        static IEnumerator PopIn(RectTransform rt)
        {
            if (rt == null) yield break;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(540f, -1170f);
            yield return Tween.Run(0.32f, k => { if (rt != null) rt.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, k); }, Tween.OutBack);
        }

        void OnHintClaim()
        {
            hintClaim.gameObject.SetActive(false);
            hintClaimed = true;
            Track("tutorial_step", ("tutorial_id", "l003_help"), ("action", "claim_confirmed"));
            DramaPuzzle.Game.Audio.GameAudio.RewardGranted();
            UpdateHelpBadges();
            Debug.Log($"[Tutorial L03] Claim → Note {wallet.Profile.NoteHints}, Character {wallet.Profile.CharacterHints}");
            ShowHintStep(null);
        }

        /// <summary>02 (kind = null): khoét 2 nút Help. 03/04: hướng dẫn chọn ô / chọn clue cho loại vừa bấm.</summary>
        void ShowHintStep(HintType? kind)
        {
            if (hintGuideRun != null) StopCoroutine(hintGuideRun);
            hintGuiding = kind;
            Track("tutorial_step", ("tutorial_id", "l003_help"), ("action", "guide_shown"), ("help_type", kind));
            tutorialRoot.gameObject.SetActive(true);
            tutorialRoot.SetAsLastSibling();
            hintGuideRun = StartCoroutine(RunHintStep(kind));
        }

        IEnumerator RunHintStep(HintType? kind)
        {
            hintCoach.gameObject.SetActive(true);
            tutorialHand.gameObject.SetActive(true);
            tutorialHand.SetAsLastSibling();
            if (hintBanner != null && kind.HasValue) hintBanner.gameObject.SetActive(false);
            float t = 0f;
            while (true)
            {
                Rect focus, pass; Vector2 hand; float coachY;
                Rect? inner = null;
                if (!kind.HasValue)
                {
                    // 240:16134: lỗ 20,1405 · 310×160 bao 2 nút; tay trên nút Auto Place (219,1495)
                    focus = new Rect(20f, 1405f, 310f, 160f); pass = focus;
                    hand = new Vector2(219f, 1495f); coachY = 1000f;
                    SetHintCoach("TRY YOUR FREE HINTS", "Need help? Tap a hint to try it!");
                }
                else if (kind == HintType.Character)
                {
                    // 240:16949: lỗ 220×260 quanh ô trống; tay lệch (+3, +41) so với tâm ô
                    string target = null;
                    foreach (var id in session.TrayActorIds) { target = id; break; }
                    if (target == null) { StopHintGuide(false); yield break; }
                    var c = FigmaPoint(board.BoardToWorld(session.SlotOf(target)));
                    focus = new Rect(c.x - 110f, c.y - 142f, 220f, 260f); pass = focus;
                    hand = new Vector2(c.x + 3f, c.y + 41f);
                    coachY = focus.yMax + 245f < 1500f ? focus.yMax + 245f : Mathf.Max(60f, focus.yMin - 340f);
                    SetHintCoach("AUTO PLACE", "Tap an empty spot to fill it!");
                }
                else
                {
                    // 240:17771: lỗ cả Notes 20,1780 · 1040×540; khung clue (240:17772) quanh clue đang mở đầu tiên
                    focus = new Rect(20f, 1780f, 1040f, 540f); pass = focus;
                    var row = FirstActiveClueRow();
                    inner = row.HasValue ? Pad(row.Value, 12f, 10f) : (Rect?)null;
                    var anchor = inner ?? new Rect(119f, 2032f, 890f, 108f);
                    hand = new Vector2(anchor.x + anchor.width * 0.77f, anchor.y + 42f);
                    coachY = 1110f;
                    SetHintCoach("CLUE HELP", "Tap a clue to place all its characters!");
                }
                tutorialDim.SetHoles(new[] { focus }, new[] { pass });
                tutorialFocus.gameObject.SetActive(true);
                PlaceDashed(tutorialFocus, inner ?? focus);
                Ui.Place(hintCoach, 90f, coachY, 950f, 290f);
                float k = Mathf.Repeat(t, 1f);
                float press = k < 0.25f ? (float)MotionEasing.EaseInOut(k / 0.25f) : k < 0.5f ? 1f - (float)MotionEasing.EaseInOut((k - 0.25f) / 0.25f) : 0f;
                Ui.Place(tutorialHand, hand.x, hand.y - 10f * press, 93f, 135f);
                tutorialHand.localScale = Vector3.one * (1f - 0.08f * press);
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        Rect? FirstActiveClueRow()
        {
            if (notes == null) return null;
            foreach (var r in notes.Rows)
            {
                if (r == null || r.Key == "HOOK" || r.Key == "REVEAL" || r.Key.Contains("#more")) continue;
                if (session.GetClueState(r.Key) != ClueState.Active) continue;
                var rr = FigmaRect(r.Rect);
                if (rr.yMin < 1780f || rr.yMax > 2320f) continue;   // chỉ dòng đang hiện trong panel
                return rr;
            }
            return null;
        }

        void SetHintCoach(string title, string body)
        {
            if (hintCoachTitle.text != title) hintCoachTitle.text = title;
            if (hintCoachBody.text != body) hintCoachBody.text = body;
        }

        /// <summary>BeginHint vừa vào chế độ chọn: loại chưa được hướng dẫn xong → hiện bước 03/04.</summary>
        void OnHintModeBegan(HintType t)
        {
            if (!hintClaimed || level == null || level.Id != HintTutorialLevel || wallet.Profile.Completed.Contains(HintTutorialLevel)) return;
            if (hintGuideDone[(int)t]) { if (hintGuideRun != null) StopHintGuide(false); return; }
            ShowHintStep(t);
        }

        /// <summary>Dùng Help thành công: loại đó xong hướng dẫn.</summary>
        void OnHintUsed(HintType t)
        {
            if (!hintClaimed) return;
            if (hintGuideDone[(int)t]) return;
            hintGuideDone[(int)t] = true;
            Track("tutorial_step", ("tutorial_id", "l003_help"), ("action", "help_completed"), ("help_type", t));
            if (hintGuideDone[0] && hintGuideDone[1]) Track("tutorial_complete", ("tutorial_id", "l003_help"));
            if (hintGuiding.HasValue && hintGuiding.Value == t) StopHintGuide(false);
        }

        /// <summary>Huỷ chế độ chọn (chạm banner / chạm ngoài): bước 03/04 về bước 02 nếu còn loại chưa hướng dẫn.</summary>
        void OnHintModeCancelled()
        {
            if (!hintGuiding.HasValue || hintGuideRun == null) return;
            if (!hintGuideDone[0] || !hintGuideDone[1]) StopHintGuide(false);
        }

        void StopHintGuide(bool closedByX)
        {
            if (hintGuideRun != null) StopCoroutine(hintGuideRun);
            hintGuideRun = null;
            hintGuiding = null;
            if (hintCoach != null) hintCoach.gameObject.SetActive(false);
            if (hintClaim != null && hintClaim.gameObject.activeSelf) return;
            if (tutorialRun == null && tutorialRoot != null) tutorialRoot.gameObject.SetActive(false);
            if (hintMode.HasValue && hintBanner != null) hintBanner.gameObject.SetActive(true);
            if (closedByX) Track("tutorial_step", ("tutorial_id", "l003_help"), ("action", "guide_closed"));
            if (closedByX) Debug.Log("[Tutorial L03] Đóng X: lần bấm Help sau vẫn hướng dẫn lại");
        }

        void ResetHintTutorial()
        {
            if (hintGuideRun != null) StopCoroutine(hintGuideRun);
            hintGuideRun = null; hintGuiding = null; hintTutorialStarted = false; hintClaimed = false;
            if (hintClaim != null) hintClaim.gameObject.SetActive(false);
            if (hintCoach != null) hintCoach.gameObject.SetActive(false);
        }
    }
}
