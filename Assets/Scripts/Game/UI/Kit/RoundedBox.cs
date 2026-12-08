using UnityEngine;
using UnityEngine.UI;

namespace DramaPuzzle.Game.UI.Kit
{
    /// <summary>
    /// Khối bo góc vẽ bằng SDF (shader "UI/Drama Rounded Box"): nền, viền nằm trong (border-box như Figma),
    /// inner shadow kiểu CSS "inset 0 -Npx", ảnh phủ kiểu object-cover. Co giãn mọi kích thước, không cần PNG 9-slice.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RoundedBox : MaskableGraphic
    {
        [SerializeField] Color fill = Color.white;
        [SerializeField] float radius = 20f;
        [SerializeField] float borderWidth;
        [SerializeField] Color borderColor = Palette.Ink;
        [Tooltip("Độ cao bóng trong ở đáy (px). CSS inset 0 -9px → 9.")]
        [SerializeField] float innerShadow;
        [SerializeField] Color innerShadowColor = new Color(0.337f, 0.22f, 0.212f, 0.16f);
        [SerializeField] Texture image;

        static Material shared;

        public Color Fill { get => fill; set { fill = value; SetVerticesDirty(); } }
        public float Radius { get => radius; set { radius = value; SetVerticesDirty(); } }
        public float BorderWidth => borderWidth;
        public Texture Image { get => image; set { image = value; SetMaterialDirty(); SetVerticesDirty(); } }

        public override Texture mainTexture => image != null ? image : s_WhiteTexture;

        public override Material defaultMaterial
        {
            get
            {
                if (shared == null)
                {
                    shared = Resources.Load<Material>("DramaRoundedBox");
                    if (shared == null) shared = new Material(Shader.Find("UI/Drama Rounded Box"));
                }
                return shared;
            }
        }

        public RoundedBox Set(Color fillColor, float r, float border = 0f, float shadow = 0f, float shadowAlpha = 0.16f)
        {
            fill = fillColor; radius = r; borderWidth = border; borderColor = Palette.Ink;
            innerShadow = shadow; innerShadowColor = Palette.WithAlpha(Palette.Ink, shadowAlpha);
            SetVerticesDirty();
            return this;
        }

        public RoundedBox SetBorder(Color c, float width) { borderColor = c; borderWidth = width; SetVerticesDirty(); return this; }

        protected override void OnEnable()
        {
            base.OnEnable();
            EnsureChannels();
        }

        void EnsureChannels()
        {
            var c = canvas;
            if (c == null) return;
            var need = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 |
                       AdditionalCanvasShaderChannels.TexCoord3 | AdditionalCanvasShaderChannels.Normal;
            if ((c.additionalShaderChannels & need) != need) c.additionalShaderChannels |= need;
        }

        protected override void OnCanvasHierarchyChanged()
        {
            base.OnCanvasHierarchyChanged();
            EnsureChannels();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            var hs = new Vector2(r.width * 0.5f, r.height * 0.5f);
            var center = r.center;
            var shape = new Vector4(radius, borderWidth, innerShadow, fill.a);
            Vector2 img = Vector2.zero;
            if (image != null && hs.x > 0 && hs.y > 0)
            {
                // object-cover: cắt giữa, giữ tỉ lệ ảnh
                float boxAspect = hs.x / hs.y, texAspect = (float)image.width / image.height;
                img = texAspect > boxAspect ? new Vector2(boxAspect / texAspect, 1f) : new Vector2(1f, texAspect / boxAspect);
            }
            // Canvas scales normals and tangents when batching UI. Keep colors in
            // vertex color and UVs so safe-area and animation scales cannot alter them.
            var tint = color;
            Color32 fillVertex = new Color(fill.r * tint.r, fill.g * tint.g, fill.b * tint.b, tint.a);
            var border = TintRgb(borderColor, tint);
            var shadow = TintRgb(innerShadowColor, tint);
            void Add(float x, float y)
            {
                vh.AddVert(new UIVertex
                {
                    position = new Vector3(x, y),
                    color = fillVertex,
                    uv0 = new Vector4(x - center.x, y - center.y, hs.x, hs.y),
                    uv1 = shape,
                    uv2 = border,
                    uv3 = shadow,
                    normal = new Vector3(img.x, img.y, 0f),
                });
            }
            Add(r.xMin, r.yMin); Add(r.xMin, r.yMax); Add(r.xMax, r.yMax); Add(r.xMax, r.yMin);
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }

        static Vector4 TintRgb(Color source, Color tint) =>
            new Vector4(source.r * tint.r, source.g * tint.g, source.b * tint.b, source.a);

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            SetVerticesDirty();
        }
#endif
    }
}
