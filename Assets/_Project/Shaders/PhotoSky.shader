Shader "JOAK/PhotoSky"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Gökyüzü yarım küresi (güneş ortada)", 2D) = "white" {}
        _Exposure ("Pozlama", Range(0, 4)) = 1.25
        _HazeHeight ("Ufuk pusu yüksekliği", Range(0.01, 0.6)) = 0.2
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Exposure;
                half _HazeHeight;
            CBUFFER_END

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _TacticalFogColor;
            float4 _TacticalFogSunColor;
            float4 _JoakSunDirection; // yüzeyden güneşe

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float3 sun = normalize(_JoakSunDirection.xyz + float3(0, 1e-4, 0));
                float azimuth = atan2(direction.x, direction.z) - atan2(sun.x, sun.z);
                float2 uv = float2(azimuth * 0.15915494 + 0.5, asin(saturate(direction.y)) * 0.63661977);
                half3 sky = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).rgb * _Exposure;

                half facing = (half)saturate(dot(direction, sun));
                sky += half3(1.0, 0.86, 0.66) * (pow(facing, 900.0) * 6.0 + pow(facing, 24.0) * 0.12);

                half3 haze = lerp(_TacticalFogColor.rgb, _TacticalFogSunColor.rgb, pow(facing, 6.0));
                half amount = (half)saturate(1.0 - direction.y / _HazeHeight);
                return half4(lerp(sky, haze, amount * amount), 1);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
