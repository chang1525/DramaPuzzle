using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.Flow
{
    /// <summary>The matching Figma tail paths share a triangle and a two-segment outline.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MainEpisodeTail : MaskableGraphic
    {
        bool outline;
        float tipFraction;

        internal void SetPath(bool drawOutline, float tip)
        {
            if (outline == drawOutline && tipFraction == tip) return;
            outline = drawOutline;
            tipFraction = tip;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            var left = new Vector2(rect.xMin, rect.yMax);
            var right = new Vector2(rect.xMax, rect.yMax);
            var tip = new Vector2(rect.xMin + rect.width * tipFraction, rect.yMin);
            if (!outline)
            {
                mesh.AddVert(left, color, Vector2.zero);
                mesh.AddVert(tip, color, Vector2.zero);
                mesh.AddVert(right, color, Vector2.zero);
                mesh.AddTriangle(0, 1, 2);
                return;
            }

            const float halfStroke = 2.5f;
            AddSegment(mesh, left, tip, halfStroke);
            AddSegment(mesh, tip, right, halfStroke);
            AddRoundJoin(mesh, left, halfStroke);
            AddRoundJoin(mesh, tip, halfStroke);
            AddRoundJoin(mesh, right, halfStroke);
        }

        void AddSegment(VertexHelper mesh, Vector2 from, Vector2 to, float halfStroke)
        {
            var delta = (to - from).normalized;
            var normal = new Vector2(-delta.y, delta.x) * halfStroke;
            int index = mesh.currentVertCount;
            mesh.AddVert(from + normal, color, Vector2.zero);
            mesh.AddVert(from - normal, color, Vector2.zero);
            mesh.AddVert(to - normal, color, Vector2.zero);
            mesh.AddVert(to + normal, color, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }

        void AddRoundJoin(VertexHelper mesh, Vector2 center, float radius)
        {
            const int segments = 12;
            int index = mesh.currentVertCount;
            mesh.AddVert(center, color, Vector2.zero);
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * (2f * Mathf.PI / segments);
                var offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                mesh.AddVert(center + offset, color, Vector2.zero);
                if (i > 0) mesh.AddTriangle(index, index + i, index + i + 1);
            }
        }
    }
}
