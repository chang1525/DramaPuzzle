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
    /// <summary>Lớp tối phủ màn trừ các lỗ (hình chữ nhật, toạ độ Figma); chỉ cho chạm xuyên ở các vùng "pass".</summary>
    public sealed class TutorialDim : MaskableGraphic, ICanvasRaycastFilter
    {
        public RectTransform space;
        /// <summary>Độ rộng viền mềm của lỗ sáng (spotlight nhân vật).</summary>
        public float feather = 28f;
        readonly List<Rect> holes = new List<Rect>(), pass = new List<Rect>(), soft = new List<Rect>();

        public void SetHoles(IEnumerable<Rect> holeRects, IEnumerable<Rect> passRects, IEnumerable<Rect> softRects = null)
        {
            holes.Clear(); holes.AddRange(holeRects);
            pass.Clear(); pass.AddRange(passRects);
            soft.Clear(); if (softRects != null) soft.AddRange(softRects);
            SetVerticesDirty();
        }

        public bool IsRaycastLocationValid(Vector2 sp, Camera cam)
        {
            if (space == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(space, sp, cam, out var l)) return true;
            var p = new Vector2(l.x, -l.y);
            foreach (var r in pass) if (r.Contains(p)) return false;
            return true;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            // chia lưới theo mép các lỗ, vẽ các ô không nằm trong lỗ nào
            var cut = new List<Rect>(holes);
            foreach (var r in soft) cut.Add(new Rect(r.x - feather, r.y - feather, r.width + 2 * feather, r.height + 2 * feather));
            var xs = new List<float> { 0f, 1080f };
            var ys = new List<float> { 0f, 2340f };
            foreach (var h in cut) { xs.Add(Mathf.Clamp(h.xMin, 0f, 1080f)); xs.Add(Mathf.Clamp(h.xMax, 0f, 1080f)); ys.Add(Mathf.Clamp(h.yMin, 0f, 2340f)); ys.Add(Mathf.Clamp(h.yMax, 0f, 2340f)); }
            xs = xs.Distinct().OrderBy(v => v).ToList();
            ys = ys.Distinct().OrderBy(v => v).ToList();
            var c = (Color32)color;
            for (int i = 0; i + 1 < xs.Count; i++)
                for (int j = 0; j + 1 < ys.Count; j++)
                {
                    var mid = new Vector2((xs[i] + xs[i + 1]) / 2f, (ys[j] + ys[j + 1]) / 2f);
                    if (cut.Any(h => h.Contains(mid))) continue;
                    int v = vh.currentVertCount;
                    vh.AddVert(new Vector3(xs[i], -ys[j]), c, Vector2.zero);
                    vh.AddVert(new Vector3(xs[i + 1], -ys[j]), c, Vector2.zero);
                    vh.AddVert(new Vector3(xs[i + 1], -ys[j + 1]), c, Vector2.zero);
                    vh.AddVert(new Vector3(xs[i], -ys[j + 1]), c, Vector2.zero);
                    vh.AddTriangle(v, v + 1, v + 2);
                    vh.AddTriangle(v, v + 2, v + 3);
                }
            // viền mềm: 4 hình thang từ mép lỗ (trong suốt) ra mép ngoài (đậm như dim)
            var clear = c; clear.a = 0;
            foreach (var r in soft)
            {
                var o = new Rect(r.x - feather, r.y - feather, r.width + 2 * feather, r.height + 2 * feather);
                Vector2[] inn = { new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax) };
                Vector2[] outr = { new Vector2(o.xMin, o.yMin), new Vector2(o.xMax, o.yMin), new Vector2(o.xMax, o.yMax), new Vector2(o.xMin, o.yMax) };
                for (int k = 0; k < 4; k++)
                {
                    int n = (k + 1) % 4, v = vh.currentVertCount;
                    vh.AddVert(new Vector3(inn[k].x, -inn[k].y), clear, Vector2.zero);
                    vh.AddVert(new Vector3(inn[n].x, -inn[n].y), clear, Vector2.zero);
                    vh.AddVert(new Vector3(outr[n].x, -outr[n].y), c, Vector2.zero);
                    vh.AddVert(new Vector3(outr[k].x, -outr[k].y), c, Vector2.zero);
                    vh.AddTriangle(v, v + 1, v + 2);
                    vh.AddTriangle(v, v + 2, v + 3);
                }
            }
        }
    }
}
