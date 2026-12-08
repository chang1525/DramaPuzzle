using System.Collections;
using System.Collections.Generic;
using DramaPuzzle.Core.Motion;
using DramaPuzzle.Game.Board;
using DramaPuzzle.Game.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Gameplay
{
    /// <summary>
    /// Cảm giác đặt nhân vật GDD §8.5, phát lại keyframe Figma section 08 từ motion_spec.json.
    /// Chỉ là hình ảnh: kết quả đúng/sai/trừ tim đã xử lý lúc thả. Vị trí xuất phát/đích thay bằng vị trí thật trong game
    /// (Figma bay từ khay tới slot; game bay từ chỗ thả tay), đường cong/biên độ còn lại giữ nguyên.
    /// Đơn vị: px Figma = đơn vị local của Board (1080×1610), Y Figma hướng xuống.
    /// </summary>
    public static class PlacementFeel
    {
        // Feel 01 · Đặt đúng (612:6): lượt 1 = Alex 612:18 (pháo thường), lượt 3 = Sophia Table 612:237 (combo 3, §8.5.1a).
        public const string CorrectFrame = "612:6", CorrectActor = "612:18", ComboActor = "612:237",
            ComboFlash = "618:1517", ComboScene = "612:10";
        public static readonly string[] CorrectTwinkles = { "623:110", "623:125", "623:140" };
        public static readonly string[] ComboTwinkles = { "623:416", "623:431", "623:446" };
        public const float CorrectStart = 0.4f, CorrectEnd = 2.02f, CorrectLand = 1.24f;
        public const float CorrectActorEnd = 1.46f, ComboSnapEnd = 2.75f, ComboSnapLand = 2.83f, ComboActorEnd = 3.51f;
        /// <summary>Mốc phun pháo (giây Figma) trên timeline actor của tier: lượt 1 Alex 0.9, lượt 3 Table 2.95.</summary>
        public const float CorrectBurstT0 = 0.9f, ComboBurstT0 = 2.95f;
        /// <summary>Hộp actor Figma (x, y, w, h trong frame) + tâm 3 lấp lánh v2 (cỡ 33/27/24) — neo theo tỉ lệ hộp actor trong game.</summary>
        static readonly Rect AlexBox = new Rect(179f, 990f, 147.956f, 231.15f), TableBox = new Rect(598.991f, 606.16f, 156.628f, 242.089f);
        static readonly Vector2[] NormalTwinkleAt = { new Vector2(183, 1010), new Vector2(319, 1035), new Vector2(205, 1095) };
        static readonly Vector2[] ComboTwinkleAt = { new Vector2(607, 632), new Vector2(743, 657), new Vector2(629, 717) };
        public static readonly float[] TwinkleSizes = { 33f, 27f, 24f };

        /// <summary>Tâm lấp lánh v2 (px frame Figma) + hộp actor Figma tương ứng của tier.</summary>
        public static Vector2[] TwinkleAnchors(bool combo, out Rect box)
        {
            box = combo ? TableBox : AlexBox;
            return combo ? ComboTwinkleAt : NormalTwinkleAt;
        }
        // Feel 02 · Đặt sai (612:987): Elise 614:122, mặt 614:242.
        public const string WrongFrame = "612:987", WrongActor = "614:122", WrongFace = "614:242";
        public const float WrongStart = 0.4f, WrongReturn = 1.45f, WrongEnd = 1.85f;
        // Feel 03 · Đặt cuối (637:2).
        public const string FinalFrame = "637:2", FinalActor = "637:236", FinalCamera = "637:6", FinalScene = "637:7",
            FinalSunburst = "637:234", FinalGlow = "637:235", FinalFlash = "637:904";
        public static readonly string[] FinalTwinkles = { "637:901", "637:902", "637:903" };
        public const float FinalStart = 0.3f, FinalMainEnd = 2.6f, FinalLand = 1.47f;

        /// <summary>Màu pháo giấy pastel unicorn §8.5.3.</summary>
        public static readonly string[] ConfettiHex = { "#FFB3D1", "#B5E8FF", "#C9B6FF", "#FFF1A8", "#B8F2D0", "#FFC9A8", "#E8C8FF", "#A8E6E2", "#FF9EC0", "#D4F5A8" };

        /// <summary>
        /// §8.5 (user 08/12): phản hồi TỨC THÌ. Figma cho nhân vật bay từ khay 0.35–0.43 s (ease-in-out) → trong game
        /// thay bằng cú hút <see cref="SnapSeconds"/> ease-out mạnh từ chỗ thả, rồi nhảy thẳng vào mốc Figma <c>snapEnd</c>
        /// (squash/rung/mặt mếu bắt đầu ngay sau đó). Phần sau mốc giữ nguyên đường cong/biên độ Figma.
        /// </summary>
        public const float SnapSeconds = 0.1f;
        public const float CorrectSnapEnd = 0.75f, CorrectSnapLand = 0.83f;
        public const float WrongSnapEnd = 0.75f, WrongSnapLand = 0.83f, WrongShakeEnd = 1.31f;
        public const float FinalSnapEnd = 0.65f, FinalSnapLand = 0.73f;

        /// <summary>Đổi thời gian game g (giây từ lúc thả) → thời gian Figma; &lt;0 nghĩa là đang trong pha hút.</summary>
        public static float FigmaTime(float g, float snapEnd) => g < SnapSeconds ? -1f : snapEnd + (g - SnapSeconds);
        /// <summary>Thời lượng game tương ứng mốc Figma <paramref name="figmaT"/>.</summary>
        public static float GameTime(float figmaT, float snapEnd) => SnapSeconds + Mathf.Max(0f, figmaT - snapEnd);

        /// <summary>Pose theo thời gian game: pha hút ease-out (cubic) từ chỗ thả về slot, scale từ cỡ lúc thả tới scale Figma tại snapEnd;
        /// sau đó lấy Figma, bỏ đoạn vượt-đích trước khi chạm (translation = 0 tới <paramref name="land"/>).</summary>
        public static ActorPose SnapPose(MotionLayer l, float g, float snapEnd, float land, float fromX, float fromY, float fromScale, double specFromX, double specFromY)
        {
            float t = FigmaTime(g, snapEnd);
            if (t < 0f)
            {
                float u = Mathf.Clamp01(g / SnapSeconds), e = 1f - (1f - u) * (1f - u) * (1f - u);
                var p = new ActorPose { x = fromX * (1f - e), y = fromY * (1f - e), alpha = 1f, rot = 0f };
                p.sx = Mathf.Lerp(fromScale, l?.Track("SCALE_X").S(snapEnd, 1f) ?? 1f, e);
                p.sy = Mathf.Lerp(fromScale, l?.Track("SCALE_Y").S(snapEnd, 1f) ?? 1f, e);
                return p;
            }
            var q = SampleActor(l, t, fromX, fromY, fromScale, specFromX, specFromY);
            if (t < land) { q.x = 0f; q.y = 0f; }
            return q;
        }

        /// <summary>Pose actor (px Figma, Y xuống) tại t: offset x,y · scale x,y · xoay · alpha.</summary>
        public struct ActorPose { public float x, y, sx, sy, rot, alpha; }

        public static ActorPose SampleActor(MotionLayer l, float t, float fromX, float fromY, float fromScale, double specFromX, double specFromY)
        {
            var p = new ActorPose();
            p.x = Replace(l?.Track("TRANSLATION_X"), specFromX, fromX).S(t, 0f);
            p.y = Replace(l?.Track("TRANSLATION_Y"), specFromY, fromY).S(t, 0f);
            p.sx = Replace(l?.Track("SCALE_X"), 0.75, fromScale).S(t, 1f);
            p.sy = Replace(l?.Track("SCALE_Y"), 0.75, fromScale).S(t, 1f);
            p.rot = l?.Track("ROTATION").S(t, 0f) ?? 0f;
            p.alpha = 1f;
            return p;
        }

        static MotionTrack Replace(MotionTrack tr, double from, double to) => tr?.WithValueReplaced(from, to);

        static void Apply(Transform tr, Vector3 restWorld, float pxToWorld, ActorPose p)
        {
            tr.position = restWorld + new Vector3(p.x, -p.y, 0f) * pxToWorld;
            tr.localScale = new Vector3(p.sx, p.sy, 1f);
            tr.localRotation = Quaternion.Euler(0f, 0f, p.rot);
        }

        /// <summary>Như Apply nhưng offset tính trong không gian local của cha → actor đi theo board khi board zoom/dịch.</summary>
        static void ApplyLocal(Transform tr, Vector3 restLocal, float pxToLocal, ActorPose p)
        {
            tr.localPosition = restLocal + new Vector3(p.x, -p.y, 0f) * pxToLocal;
            tr.localScale = new Vector3(p.sx, p.sy, 1f);
            tr.localRotation = Quaternion.Euler(0f, 0f, p.rot);
        }

        // ------------------------------------------------------------------ 8.5.1 Đặt đúng
        /// <summary>
        /// §8.5.1 + §8.5.1a. <paramref name="combo"/> 1–2: actor theo Alex 612:18 + pháo thường (seed lượt 1/lượt 2 Feel 01);
        /// ≥3: actor theo Sophia Table 612:237 + pháo combo + flash trắng 618:1517 + rung scene 612:10.
        /// Pháo/lấp lánh chạy cùng đồng hồ với actor (mốc Figma, không dời sớm). Mảnh back nằm ngay dưới actor trong ActorLayer,
        /// mảnh front + lấp lánh + flash nằm ở <paramref name="overlay"/> (trên HUD, như frame Figma).
        /// </summary>
        public static IEnumerator Correct(ActorView view, Vector3 dropWorld, float dropScale, BoardView board, RectTransform overlay, int combo)
        {
            bool big = combo >= 3;
            var layer = MotionLibrary.Layer(CorrectFrame, big ? ComboActor : CorrectActor);
            float snapEnd = big ? ComboSnapEnd : CorrectSnapEnd, land = big ? ComboSnapLand : CorrectSnapLand, actorEnd = big ? ComboActorEnd : CorrectActorEnd;
            double sfx = big ? -22.0 : -84.0, sfy = big ? 947.0 : 572.0;
            var boardRt = board.Rect;
            float px = boardRt.lossyScale.x;
            var tr = view.transform;
            var rest = tr.position;
            float fx = (dropWorld.x - rest.x) / px, fy = -(dropWorld.y - rest.y) / px;

            var fx3 = BurstFx.Create(view, board, overlay, combo, px);
            var flashL = big ? MotionLibrary.Layer(CorrectFrame, ComboFlash) : null;
            var sceneL = big ? MotionLibrary.Layer(CorrectFrame, ComboScene) : null;
            Image flash = null;
            if (big && overlay != null)
            {
                flash = Ui.Stretch("FX - Win flash", overlay).gameObject.AddComponent<Image>();
                flash.color = new Color(1, 1, 1, 0); flash.raycastTarget = false;
                flash.transform.SetSiblingIndex(fx3.FirstOverlayIndex);
            }
            int token = 0;
            if (big)
            {
                if (shakeBoard != boardRt) { shakeBoard = boardRt; shakeBase = boardRt.localPosition; }
                token = ++shakeToken;
            }
            var shake = sceneL?.Track("TRANSLATION_X");

            view.ActiveEffects++;
            bool actorDone = false;
            float end = Mathf.Max(actorEnd, fx3.EndTime, flashL?.Track("OPACITY")?.Count > 0 ? 3.59f : 0f);
            yield return MotionLibrary.Play(0f, GameTime(end, snapEnd), g =>
            {
                float t = FigmaTime(g, snapEnd);
                if (!actorDone)
                {
                    if (tr != null) Apply(tr, rest, px, SnapPose(layer, g, snapEnd, land, fx, fy, dropScale, sfx, sfy));
                    if (t >= actorEnd)
                    {
                        actorDone = true;
                        if (tr != null) { tr.position = rest; tr.localScale = Vector3.one; tr.localRotation = Quaternion.identity; }
                        if (view != null) view.ActiveEffects--;
                    }
                }
                fx3.Update(t);
                if (flash != null) flash.color = new Color(1, 1, 1, flashL.SampleOr("OPACITY", t, 0f));
                if (shake != null && boardRt != null && token == shakeToken && shakeBoard == boardRt && t >= shake.TimeAt(1) - 1e-3)
                    boardRt.localPosition = shakeBase + new Vector3(shake.S(t, 0f) * boardRt.localScale.x, 0f, 0f);
            });
            if (!actorDone)
            {
                if (tr != null) { tr.position = rest; tr.localScale = Vector3.one; tr.localRotation = Quaternion.identity; }
                if (view != null) view.ActiveEffects--;
            }
            if (big && token == shakeToken && shakeBoard == boardRt) { if (boardRt != null) boardRt.localPosition = shakeBase; shakeBoard = null; }
            fx3.Destroy();
            if (flash != null) Object.Destroy(flash.gameObject);
        }

        // Rung scene combo: một board chỉ có một gốc nghỉ; lượt combo sau tiếp quản, Final huỷ rung trước khi zoom.
        static RectTransform shakeBoard;
        static Vector3 shakeBase;
        static int shakeToken;

        /// <summary>Huỷ rung đang chạy và trả board về gốc nghỉ (gọi trước Final và khi rời màn).</summary>
        public static void StopShake()
        {
            if (shakeBoard != null) shakeBoard.localPosition = shakeBase;
            shakeBoard = null; shakeToken++;
        }

        /// <summary>Dọn mọi object "FX - …" còn sót khi coroutine bị dừng giữa chừng (về Main / vào level khác).</summary>
        public static void ClearFx(params RectTransform[] layers)
        {
            foreach (var l in layers)
            {
                if (l == null) continue;
                for (int i = l.childCount - 1; i >= 0; i--)
                {
                    var c = l.GetChild(i);
                    if (c.name.StartsWith("FX - ")) Object.Destroy(c.gameObject);
                }
            }
        }

        // ------------------------------------------------------------------ 8.5.2 Đặt sai
        public static IEnumerator Wrong(ActorView ghost, Vector3 slotWorld, Vector3 trayWorld, float trayScale, BoardView board, GameplayArt art, System.Random rng)
        {
            var layer = MotionLibrary.Layer(WrongFrame, WrongActor);
            float px = board.Rect.lossyScale.x;
            var tr = ghost.transform;
            var drop = tr.position;
            float s0 = tr.localScale.x;
            float fx = (drop.x - slotWorld.x) / px, fy = -(drop.y - slotWorld.y) / px;
            float tx = (trayWorld.x - slotWorld.x) / px, ty = -(trayWorld.y - slotWorld.y) / px;
            var face = SadFace(ghost, art, rng);
            var faceAlpha = MotionLibrary.Layer(WrongFrame, WrongFace)?.Track("OPACITY");
            yield return MotionLibrary.Play(0f, GameTime(WrongEnd, WrongSnapEnd), g =>
            {
                if (tr == null) return;
                float t = FigmaTime(g, WrongSnapEnd);
                bool back = t >= WrongReturn;
                var p = back ? SampleActor(layer, t, tx, ty, trayScale, -521.0, 987.0)
                             : SnapPose(layer, g, WrongSnapEnd, WrongSnapLand, fx, fy, s0, -521.0, 987.0);
                // Ghost có liftScale riêng: scale Figma tính tương đối với kích thước nghỉ ở slot (=1).
                Apply(tr, slotWorld, px, p);
                // mặt mếu hiện ngay khi chạm slot (Figma 0.87 → kéo sớm về 0.83)
                if (face != null) face.color = new Color(1f, 1f, 1f, t >= WrongSnapLand && t < 0.87f ? 1f : faceAlpha.S(t, t >= 0.87f && t < 1.47f ? 1f : 0f));
            });
            if (face != null) Object.Destroy(face.gameObject);
        }

        /// <summary>Mặt mếu random 1/3, neo theo ô tên (§8.5.2): tâm ngang = tâm ô tên; tâm cao hơn mép trên ô tên 0.735×rộng; rộng 0.75×rộng ô tên.</summary>
        public static Image SadFace(ActorView view, GameplayArt art, System.Random rng)
        {
            if (art == null || art.sadFaces == null || art.sadFaces.Length == 0) return null;
            var sprite = art.sadFaces[rng.Next(art.sadFaces.Length)];
            if (sprite == null) return null;
            var plate = FacePlacement(view.NameplateRect());
            var go = new GameObject("FX - Sad Face", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(view.transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            float w = plate.z, h = w * sprite.rect.height / sprite.rect.width;
            rt.sizeDelta = new Vector2(w, h);
            rt.localPosition = new Vector3(plate.x, plate.y, 0f);
            var img = go.AddComponent<Image>();
            img.sprite = sprite; img.raycastTarget = false; img.color = new Color(1, 1, 1, 0);
            return img;
        }

        /// <summary>Từ rect ô tên (local actor: x tâm, y mép trên, rộng) → (x tâm mặt, y tâm mặt, rộng mặt). Y lên.</summary>
        public static Vector3 FacePlacement(Vector3 plateCenterTopWidth)
        {
            float w = plateCenterTopWidth.z;
            return new Vector3(plateCenterTopWidth.x, plateCenterTopWidth.y + 0.735f * w, 0.75f * w);
        }

        // ------------------------------------------------------------------ 8.5.3 Đặt cuối
        public static IEnumerator Final(ActorView view, Vector3 dropWorld, float dropScale, BoardView board, RectTransform overlay, GameplayArt art)
        {
            var spec = MotionLibrary.Spec?.Frame(FinalFrame);
            var actor = spec?.Layer(FinalActor);
            float px = board.Rect.lossyScale.x;
            var tr = view.transform;
            var rest = tr.position;
            var restLocal = tr.localPosition;
            // Pose actor theo toạ độ local của cha (nằm trong board) để actor zoom/dịch cùng scene và sunburst.
            float pxLocal = tr.parent != null ? px / Mathf.Max(1e-5f, tr.parent.lossyScale.x) : px;
            float fx = (dropWorld.x - rest.x) / px, fy = -(dropWorld.y - rest.y) / px;
            view.ActiveEffects++;

            StopShake(); // rung combo còn dở → về gốc nghỉ trước khi zoom
            var boardRt = board.Rect;
            var boardPos = boardRt.localPosition; var boardScale = boardRt.localScale; var boardPivot = boardRt.pivot;
            // Zoom quanh tâm scene: tính vị trí tâm trước/sau (pivot board không nhất thiết ở giữa).
            Vector3 centerLocal = (Vector3)(boardRt.rect.center);
            var cam = spec?.Layer(FinalCamera); var scene = spec?.Layer(FinalScene);

            var actorLayer = board.ActorLayer;
            var sun = Glow(actorLayer, "FX - Sunburst", SunburstSprite(), 460f, view, new Color(1f, 0.83f, 0.25f));
            var glow = Glow(actorLayer, "FX - Glow", GlowSprite(), 340f, view, new Color(1f, 0.95f, 0.6f));
            var flash = Ui.Stretch("FX - Win flash", boardRt).gameObject.AddComponent<Image>();
            flash.color = new Color(1, 1, 1, 0); flash.raycastTarget = false;
            var sunL = spec?.Layer(FinalSunburst); var glowL = spec?.Layer(FinalGlow); var flashL = spec?.Layer(FinalFlash);

            bool burst = false, confetti = false;
            yield return MotionLibrary.Play(0f, GameTime(FinalMainEnd, FinalSnapEnd), g =>
            {
                if (tr == null || boardRt == null) return;
                ApplyLocal(tr, restLocal, pxLocal, SnapPose(actor, g, FinalSnapEnd, FinalSnapLand, fx, fy, dropScale, -22.0, 947.0));
                float t = Mathf.Max(FinalSnapEnd, FigmaTime(g, FinalSnapEnd));
                float z = cam.SampleOr("SCALE_XY", t, 1f);
                float cx = cam.SampleOr("TRANSLATION_X", t, 0f) + scene.SampleOr("TRANSLATION_X", t, 0f);
                float cy = cam.SampleOr("TRANSLATION_Y", t, 0f);
                boardRt.localScale = new Vector3(boardScale.x * z, boardScale.y * z, 1f);
                // giữ tâm scene đứng yên khi scale quanh pivot
                var drift = Vector3.Scale(centerLocal, boardRt.localScale - boardScale);
                boardRt.localPosition = boardPos - drift + new Vector3(cx, -cy, 0f);
                FollowActor(sun.rectTransform, view);
                FollowActor(glow.rectTransform, view);
                SetFx(sun.rectTransform, sun, sunL, t);
                SetFx(glow.rectTransform, glow, glowL, t);
                flash.color = new Color(1, 1, 1, flashL.SampleOr("OPACITY", t, 0f));
                if (!burst && t >= 1.05f) { burst = true; view.StartCoroutine(Particles(view, board, FinalFrame, FinalTwinkles, 1.05f, 2.1f)); }
                if (!confetti && t >= 1.24f && overlay != null) { confetti = true; view.StartCoroutine(Confetti(overlay, board, spec)); }
            });
            if (boardRt != null) { boardRt.localScale = boardScale; boardRt.localPosition = boardPos; boardRt.pivot = boardPivot; }
            if (tr != null) { tr.localPosition = restLocal; tr.localScale = Vector3.one; tr.localRotation = Quaternion.identity; }
            if (sun != null) Object.Destroy(sun.gameObject);
            if (glow != null) Object.Destroy(glow.gameObject);
            if (flash != null) Object.Destroy(flash.gameObject);
            view.ActiveEffects--;
        }

        static float SampleOr(this MotionLayer l, string field, float t, float fallback) => l != null ? (float)l.Sample(field, t, fallback) : fallback;

        static void SetFx(RectTransform rt, Image img, MotionLayer l, float t)
        {
            if (rt == null) return;
            float s = l.SampleOr("SCALE_XY", t, 1f);
            rt.localScale = new Vector3(s, s, 1f);
            rt.localRotation = Quaternion.Euler(0, 0, l.SampleOr("ROTATION", t, 0f));
            var c = img.color; c.a = l.SampleOr("OPACITY", t, 0f); img.color = c;
        }

        /// <summary>Sunburst/Glow đặt sau lưng actor, tâm cao hơn tâm actor 20 px (Figma 637:234 tâm 677,707 · actor tâm 677,727).</summary>
        static Image Glow(RectTransform layer, string name, Sprite sprite, float size, ActorView view, Color color)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(layer, false);
            rt.SetSiblingIndex(view.transform.GetSiblingIndex());
            rt.sizeDelta = new Vector2(size, size);
            FollowActor(rt, view);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite; img.raycastTarget = false; img.color = new Color(color.r, color.g, color.b, 0f);
            return img;
        }

        /// <summary>Đặt tâm FX tại tâm actor (trong cùng layer, +20 px lên trên) — gọi mỗi frame để tia không trượt khi actor nảy hay scene zoom.</summary>
        static void FollowActor(RectTransform fx, ActorView view)
        {
            if (fx == null || view == null) return;
            var parent = fx.parent;
            var c = parent.InverseTransformPoint(view.Rect.TransformPoint(view.Rect.rect.center));
            fx.localPosition = new Vector3(c.x, c.y + 20f, fx.localPosition.z);
        }

        // ------------------------------------------------------------------ Hạt Feel 03: 3 lấp lánh kiểu cũ (§8.5.3 — không tim)
        static readonly Vector2[] TwinkleAnchor = { new Vector2(-0.38f, 0.12f), new Vector2(0.4f, 0.3f), new Vector2(0.02f, 0.02f) };

        static IEnumerator Particles(ActorView view, BoardView board, string frame, string[] twinkles, float from, float to)
        {
            var spec = MotionLibrary.Spec?.Frame(frame);
            if (spec == null || view == null) yield break;
            var layer = board.ActorLayer;
            var size = view.Rect.rect.size;
            var top = view.Rect.TransformPoint(new Vector3(view.Rect.rect.center.x, view.Rect.rect.yMax, 0));
            var list = new List<(RectTransform rt, Image img, MotionLayer l, Vector3 rest)>();
            for (int i = 0; i < twinkles.Length; i++)
            {
                var a = TwinkleAnchor[i % TwinkleAnchor.Length];
                list.Add(Spawn(layer, "FX - Twinkle", TwinkleSprite(), new Vector2(40, 40), new Color(1f, 0.93f, 0.55f), spec.Layer(twinkles[i]),
                    top + view.Rect.TransformVector(new Vector3(a.x * size.x, -a.y * size.y, 0))));
            }
            float px = board.Rect.lossyScale.x;
            yield return MotionLibrary.Play(from, to, t =>
            {
                foreach (var p in list)
                {
                    if (p.rt == null) continue;
                    p.rt.position = p.rest + new Vector3(p.l.SampleOr("TRANSLATION_X", t, 0f), -p.l.SampleOr("TRANSLATION_Y", t, 0f), 0f) * px;
                    float s = p.l.SampleOr("SCALE_XY", t, 1f);
                    p.rt.localScale = new Vector3(s, s, 1f);
                    p.rt.localRotation = Quaternion.Euler(0, 0, p.l.SampleOr("ROTATION", t, 0f));
                    var c = p.img.color; c.a = p.l.SampleOr("OPACITY", t, 0f); p.img.color = c;
                }
            });
            foreach (var p in list) if (p.rt != null) Object.Destroy(p.rt.gameObject);
        }

        static (RectTransform, Image, MotionLayer, Vector3) Spawn(RectTransform parent, string name, Sprite sprite, Vector2 size, Color color, MotionLayer l, Vector3 world)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.SetAsLastSibling();
            rt.sizeDelta = size;
            rt.position = world;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite; img.raycastTarget = false; img.color = new Color(color.r, color.g, color.b, 0f);
            return (rt, img, l, world);
        }

        // ------------------------------------------------------------------ Pháo giấy 160 mảnh (một đợt, 2 góc dưới scene)
        static IEnumerator Confetti(RectTransform overlay, BoardView board, MotionFrame spec)
        {
            if (spec == null) yield break;
            var layers = new List<MotionLayer>(spec.Named("FX - Confetti"));
            if (layers.Count == 0) yield break;
            var b = board.Rect;
            // góc dưới trái/phải của scene (world)
            var left = b.TransformPoint(new Vector3(b.rect.xMin + 30f, b.rect.yMin + 30f, 0));
            var right = b.TransformPoint(new Vector3(b.rect.xMax - 30f, b.rect.yMin + 30f, 0));
            float px = b.lossyScale.x;
            var items = new List<(RectTransform rt, Image img, MotionLayer l, Vector3 rest)>();
            var shapes = ConfettiSprites();
            for (int i = 0; i < layers.Count; i++)
            {
                var l = layers[i];
                bool fromLeft = l.Track("TRANSLATION_X")?.LastValue >= 0;
                ColorUtility.TryParseHtmlString(ConfettiHex[i % ConfettiHex.Length], out var c);
                int shape = i % shapes.Length;
                var size = shape == 0 ? new Vector2(14, 24) : shape == 1 ? new Vector2(16, 16) : new Vector2(26, 26);
                items.Add(Spawn(overlay, "FX - Confetti", shapes[shape], size, c, l, fromLeft ? left : right));
            }
            yield return MotionLibrary.Play(1.24f, 3.6f, t =>
            {
                foreach (var p in items)
                {
                    if (p.rt == null) continue;
                    p.rt.position = p.rest + new Vector3(p.l.SampleOr("TRANSLATION_X", t, 0f), -p.l.SampleOr("TRANSLATION_Y", t, 0f), 0f) * px;
                    float s = p.l.SampleOr("SCALE_XY", t, 1f);
                    p.rt.localScale = new Vector3(p.l.SampleOr("SCALE_X", t, s), p.l.SampleOr("SCALE_Y", t, s), 1f);
                    p.rt.localRotation = Quaternion.Euler(0, 0, p.l.SampleOr("ROTATION", t, 0f));
                    var c = p.img.color; c.a = p.l.SampleOr("OPACITY", t, 0f); p.img.color = c;
                }
            });
            foreach (var p in items) if (p.rt != null) Object.Destroy(p.rt.gameObject);
        }

        // ------------------------------------------------------------------ Sprite tự vẽ (chưa có asset export)
        static Sprite sunburst, glowSprite, twinkle;
        static Sprite[] confettiShapes;

        /// <summary>Sunburst 12 tia, viền blur mềm (§8.5.3: không tia cứng).</summary>
        static Sprite SunburstSprite() => sunburst != null ? sunburst : sunburst = Procedural(256, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(y, x);
            float ray = 0.5f + 0.5f * Mathf.Cos(a * 12f);
            float edge = Mathf.Lerp(0.55f, 1f, Mathf.SmoothStep(0f, 1f, ray));
            return Mathf.Clamp01((edge - r) / 0.18f) * Mathf.Clamp01(1.15f - r);
        });

        static Sprite GlowSprite() => glowSprite != null ? glowSprite : glowSprite = Procedural(128, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            return Mathf.Clamp01(1f - r) * Mathf.Clamp01(1f - r);
        });

        static Sprite TwinkleSprite() => twinkle != null ? twinkle : twinkle = Procedural(64, (x, y) =>
        {
            float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
            float star = Mathf.Pow(ax, 0.5f) + Mathf.Pow(ay, 0.5f);
            return Mathf.Clamp01((1f - star) * 4f);
        });

        /// <summary>Giấy chữ nhật, chấm, sao, tim — trắng với viền xám 72% → nhân màu ra viền đậm hơn ~28% (§8.5.3).</summary>
        static Sprite[] ConfettiSprites()
        {
            if (confettiShapes != null) return confettiShapes;
            System.Func<float, float, float> rect = (x, y) => Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) - 0.85f;
            System.Func<float, float, float> dot = (x, y) => Mathf.Sqrt(x * x + y * y) - 0.85f;
            System.Func<float, float, float> star = (x, y) =>
            {
                float a = Mathf.Atan2(y, x), r = Mathf.Sqrt(x * x + y * y);
                return r - Mathf.Lerp(0.42f, 0.95f, 0.5f + 0.5f * Mathf.Cos(a * 5f + Mathf.PI / 2f));
            };
            System.Func<float, float, float> heart = (x, y) =>
            {
                float yy = -y * 1.15f + 0.25f, xx = x * 1.15f;
                float v = Mathf.Pow(xx * xx + yy * yy - 0.5f, 3f) - xx * xx * yy * yy * yy;
                return v * 3f;
            };
            confettiShapes = new[] { Outlined(rect, 0.12f), Outlined(dot, 0.12f), Outlined(star, 0.12f), Outlined(heart, 0.15f) };
            return confettiShapes;
        }

        static Sprite Outlined(System.Func<float, float, float> sdf, float border)
        {
            const int n = 48;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float x = (i + 0.5f) / n * 2f - 1f, y = (j + 0.5f) / n * 2f - 1f;
                    float d = sdf(x, y);
                    float alpha = Mathf.Clamp01(-d * n * 0.5f + 0.5f);
                    float inner = Mathf.Clamp01((-d - border) * n * 0.5f + 0.5f);
                    float g = Mathf.Lerp(0.72f, 1f, inner);
                    px[j * n + i] = new Color(g, g, g, alpha);
                }
            tex.SetPixels(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite Procedural(int n, System.Func<float, float, float> alpha)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float x = (i + 0.5f) / n * 2f - 1f, y = (j + 0.5f) / n * 2f - 1f;
                    px[j * n + i] = new Color(1, 1, 1, alpha(x, y));
                }
            tex.SetPixels(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
