Shader "JOAK/Foliage"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Yaprak (A: kesim)", 2D) = "white" {}
        [MainColor] _BaseColor ("Renk", Color) = (1, 1, 1, 1)
        _Cutoff ("Kesim eşiği", Range(0, 1)) = 0.4
        _Wind ("Rüzgar (m)", Range(0, 0.5)) = 0.08
        _Translucency ("Işık geçirgenliği", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        LOD 200
        Cull Off

        HLSLINCLUDE
        #define JOAK_FOLIAGE 1
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Cutoff;
            half _Wind;
            half _Translucency;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        // Köşe rengi: R esneme payı, G iç gölge, B faz.
        float3 ApplyWind(float3 positionWS, half4 paint)
        {
            float phase = paint.b * 6.283 + dot(positionWS.xz, float2(0.13, 0.17));
            float gust = 0.6 + 0.4 * sin(_Time.y * 0.6 + positionWS.x * 0.03);
            float2 sway = float2(sin(_Time.y * 1.7 + phase), cos(_Time.y * 1.3 + phase * 1.7));
            positionWS.xz += sway * (gust * _Wind * paint.r);
            return positionWS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Project/Shaders/TacticalFog.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half2 shade : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionWS = ApplyWind(TransformObjectToWorld(input.positionOS.xyz), input.color);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                output.shade = half2(input.color.g, frac(dot(origin.xz, float2(0.317, 0.713))));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 leaf = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                clip(leaf.a - _Cutoff);

                float3 normalWS = normalize(input.normalWS);
                float3 viewDirection = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));

                // Her ağaç biraz farklı tonda.
                half3 albedo = leaf.rgb * _BaseColor.rgb;
                albedo *= lerp(half3(0.82, 0.9, 0.9), half3(1.16, 1.06, 0.92), input.shade.y);

                half wrapped = saturate(dot((half3)normalWS, light.direction) * 0.6 + 0.4);
                half through = pow(saturate(dot((half3)viewDirection, -light.direction)), 4.0) * _Translucency;
                half shadow = light.shadowAttenuation;
                half3 direct = light.color * (wrapped * wrapped * 1.15 + through * 0.6) * shadow;
                half3 ambient = SampleSH(normalWS) * input.shade.x;
                half3 color = albedo * (direct * lerp(0.55, 1.0, input.shade.x) + ambient);
                return half4(ApplyTacticalFog(color, input.positionWS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Assets/_Project/Shaders/SilhouettePasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #include "Assets/_Project/Shaders/SilhouettePasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_instancing
            #include "Assets/_Project/Shaders/SilhouettePasses.hlsl"
            ENDHLSL
        }
    }

    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
