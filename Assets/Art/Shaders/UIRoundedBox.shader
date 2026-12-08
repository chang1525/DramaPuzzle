// Khối bo góc cho uGUI tính bằng SDF: nền, viền trong (border-box như Figma/CSS),
// inner shadow kiểu CSS "inset 0 -Npx 0 color" và ảnh phủ kiểu object-cover.
// Tham số theo từng đỉnh (RoundedBox.cs) để mọi khối dùng chung 1 material.
//  uv0.xy = toạ độ px so với tâm, uv0.zw = nửa kích thước
//  uv1    = (bán kính, độ dày viền, độ lệch inner shadow theo trục y, alpha nền)
//  uv2    = màu viền, uv3 = màu inner shadow
//  color.rgb = màu nền đã áp tint, color.a = alpha Graphic/CanvasGroup
//  normal.xy = tỉ lệ u,v của ảnh phủ cover (cắt giữa, >0 = có ảnh)
Shader "UI/Drama Rounded Box"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                float4 uv2 : TEXCOORD2;
                float4 uv3 : TEXCOORD3;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 fillAndOpacity : COLOR;
                float4 local : TEXCOORD0;
                float4 shape : TEXCOORD1;
                fixed4 border : TEXCOORD2;
                fixed4 shadow : TEXCOORD3;
                float4 world : TEXCOORD4;
                float3 img : TEXCOORD5;
            };

            sampler2D _MainTex;
            float4 _ClipRect;

            v2f vert (appdata v)
            {
                v2f o;
                o.world = v.vertex;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.fillAndOpacity = v.color;
                o.local = v.uv0;
                o.shape = v.uv1;
                o.border = v.uv2;
                o.shadow = v.uv3;
                o.img = float3(v.normal.xy, v.normal.x > 0.0001 ? 1.0 : 0.0);
                return o;
            }

            float sdRoundBox(float2 p, float2 b, float r)
            {
                float2 q = abs(p) - b + r;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 p = i.local.xy;
                float2 hs = i.local.zw;
                float r = min(i.shape.x, min(hs.x, hs.y));
                float bw = i.shape.y;
                float sh = i.shape.z;

                float d = sdRoundBox(p, hs, r);
                float aa = max(fwidth(d), 1e-4);
                float outer = saturate(0.5 - d / aa);

                fixed4 fill = fixed4(i.fillAndOpacity.rgb, i.shape.w);
                if (i.img.z > 0.5)
                {
                    float2 t = (p + hs) / (2.0 * hs);
                    fill *= tex2D(_MainTex, 0.5 + (t - 0.5) * i.img.xy);
                }

                // inner shadow: vùng trong padding-box nhưng ngoài padding-box dịch lên sh px
                float2 ih = max(hs - bw, 0.0001);
                float ir = max(r - bw, 0.0);
                float dInner = sdRoundBox(p, ih, min(ir, min(ih.x, ih.y)));
                float dHole = sdRoundBox(p - float2(0, sh), ih, min(ir, min(ih.x, ih.y)));
                float inShadow = saturate(0.5 - dInner / aa) * saturate(0.5 + dHole / aa) * step(0.001, abs(sh));
                fixed3 col = lerp(fill.rgb, i.shadow.rgb, i.shadow.a * inShadow);
                float a = lerp(fill.a, 1.0, i.shadow.a * inShadow * (1.0 - fill.a));

                // viền: phần nằm giữa mép ngoài và mép trong
                float inBorder = bw > 0.0 ? saturate(0.5 + (d + bw) / aa) : 0.0;
                col = lerp(col, i.border.rgb, inBorder * i.border.a);
                a = lerp(a, 1.0, inBorder * i.border.a);

                fixed4 c = fixed4(col, a * outer * i.fillAndOpacity.a);
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a - 0.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
