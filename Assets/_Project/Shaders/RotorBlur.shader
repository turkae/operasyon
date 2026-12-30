Shader "JOAK/RotorBlur"
{
    Properties
    {
        _BladeColor ("Pal", Color) = (0.08, 0.09, 0.1, 0.55)
        _TipColor ("Uç bandı", Color) = (0.95, 0.75, 0.15, 0.5)
        _Blades ("Pal sayısı", Range(2, 6)) = 4
        _Speed ("Görsel dönüş (tur/sn)", Range(0, 12)) = 3.6
        _Trail ("İz keskinliği", Range(1, 12)) = 4
        _DiscAlpha ("Disk sisi", Range(0, 0.5)) = 0.08
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline"
               "IgnoreProjector" = "True" }

        Pass
        {
            Name "Rotor"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "TacticalFog.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BladeColor;
                half4 _TipColor;
                float _Blades;
                float _Speed;
                float _Trail;
                float _DiscAlpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float r = length(p);
                float turn = atan2(p.y, p.x) / 6.2831853;
                float aa = max(fwidth(r), 0.002);
                float disc = (1.0 - smoothstep(1.0 - aa * 2.0, 1.0, r)) * smoothstep(0.07, 0.1, r);

                float lead = frac((turn + _Time.y * _Speed) * floor(_Blades));
                float ghost = frac((turn - _Time.y * _Speed * 0.23) * floor(_Blades));
                float streak = pow(saturate(1.0 - lead), _Trail) + pow(saturate(1.0 - ghost), _Trail * 2.0) * 0.35;

                float tip = smoothstep(0.88, 0.9, r);
                half4 color = lerp(_BladeColor, _TipColor, (half)tip);
                color.a *= (half)saturate(streak);
                color.a = (half)saturate((color.a + _DiscAlpha) * disc);
                color.rgb = ApplyTacticalFog(color.rgb, input.positionWS);
                return color;
            }
            ENDHLSL
        }
    }
}
