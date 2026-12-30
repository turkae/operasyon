Shader "JOAK/UI/GlassHUD"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        [Enum(Circle,0,RoundedRect,1)] _Shape ("Şekil", Float) = 0
        _FillColor ("Cam rengi", Color) = (0.05, 0.07, 0.09, 0.45)
        _BorderColor ("Kenar rengi", Color) = (1, 1, 1, 0.85)
        _BorderPx ("Kenar (piksel)", Range(0, 8)) = 1.5
        _RadiusPx ("Köşe yarıçapı (piksel)", Range(0, 64)) = 12
        _Press ("Basılma parıltısı", Range(0, 1)) = 0
        _ArcColor ("Yay rengi (kehribar)", Color) = (1, 0.74, 0.18, 1)
        _ArcStart ("Yay başlangıcı (tur)", Range(0, 1)) = 0.6
        _ArcSweep ("Yay uzunluğu (tur)", Range(0, 1)) = 0
        _ArcPx ("Yay kalınlığı (piksel)", Range(1, 10)) = 3
        _Rings ("Radar halka sayısı", Range(0, 5)) = 0
        _CrossAlpha ("Radar artı saydamlığı", Range(0, 1)) = 0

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
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent"
               "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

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
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 localPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            fixed4 _FillColor;
            fixed4 _BorderColor;
            fixed4 _ArcColor;
            float _Shape, _BorderPx, _RadiusPx, _Press, _ArcStart, _ArcSweep, _ArcPx, _Rings, _CrossAlpha;
            float4 _ClipRect;

            v2f Vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.localPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 Frag(v2f i) : SV_Target
            {
                // UV türevinden öğenin piksel boyutu: öğe başına parametre gerekmez.
                float2 sizePx = 1.0 / max(fwidth(i.uv), float2(1e-5, 1e-5));
                float2 p = (i.uv - 0.5) * sizePx;
                float radius = min(sizePx.x, sizePx.y) * 0.5;

                float d;
                if (_Shape < 0.5)
                {
                    d = length(p) - radius;
                }
                else
                {
                    float corner = min(_RadiusPx, radius);
                    float2 q = abs(p) - (sizePx * 0.5 - corner);
                    d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - corner;
                }

                float coverage = saturate(0.5 - d);
                float border = coverage * saturate(d + _BorderPx + 0.5);

                fixed4 color = _FillColor;
                color.rgb += saturate(i.uv.y - 0.5) * 0.08;
                color.rgb = lerp(color.rgb, 1.0, _Press * 0.25);
                color.a = saturate(color.a + _Press * 0.2);
                color = lerp(color, _BorderColor, border);

                float glow = exp(min(d, 0.0) / 9.0) * _Press;
                color.rgb += glow * 0.6;
                color.a = saturate(color.a + glow * 0.5);

                float centreDistance = length(p);
                if (_Rings > 0.5)
                {
                    float spacing = radius / (floor(_Rings) + 1.0);
                    float ring = abs(frac(centreDistance / spacing + 0.5) - 0.5) * spacing;
                    float line0 = saturate(1.0 - ring) * step(spacing * 0.5, centreDistance)
                                  * step(centreDistance, radius - spacing * 0.5);
                    color = lerp(color, fixed4(1, 1, 1, 0.3), line0);
                }

                if (_CrossAlpha > 0.0)
                {
                    float cross0 = saturate(saturate(1.0 - abs(p.x)) + saturate(1.0 - abs(p.y)));
                    color = lerp(color, fixed4(1, 1, 1, _CrossAlpha), cross0 * coverage);
                }

                if (_ArcSweep > 0.0)
                {
                    float turn = frac(atan2(p.x, p.y) / 6.2831853);
                    float inside = step(frac(turn - _ArcStart), _ArcSweep);
                    float band = coverage * saturate(d + _ArcPx + 0.5);
                    color = lerp(color, _ArcColor, band * inside);
                }

                color.a *= coverage;
                color *= i.color;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(i.localPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif

                return color;
            }
            ENDCG
        }
    }
}
