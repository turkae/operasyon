Shader "JOAK/TacticalFogTerrain"
{
    Properties
    {
        _RockTex ("Kaya dokusu (isteğe bağlı)", 2D) = "white" {}
        _GrassTex ("Kuru ot dokusu (isteğe bağlı)", 2D) = "white" {}
        _DirtTex ("Toprak dokusu (isteğe bağlı)", 2D) = "white" {}
        _RockColor ("Kaya (terracotta)", Color) = (0.55, 0.30, 0.17, 1)
        _StrataColor ("Kaya katmanı (hardal)", Color) = (0.66, 0.49, 0.24, 1)
        _GrassColor ("Kuru ot", Color) = (0.52, 0.45, 0.23, 1)
        _DirtColor ("Toprak", Color) = (0.34, 0.23, 0.14, 1)
        _AsphaltColor ("Asfalt", Color) = (0.13, 0.135, 0.14, 1)
        _Tiling ("Doku ölçeği (1/m)", Range(0.02, 2)) = 0.25
        _NoiseScale ("Leke ölçeği (1/m)", Range(0.01, 1)) = 0.12
        _BumpStrength ("Pürüz", Range(0, 0.3)) = 0.08
        _Smoothness ("Parlaklık", Range(0, 0.5)) = 0.06
        [Toggle] _UseVertexColor ("Vertex rengi: R ot, G toprak, B asfalt", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        LOD 200

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _RockColor;
            half4 _StrataColor;
            half4 _GrassColor;
            half4 _DirtColor;
            half4 _AsphaltColor;
            float _Tiling;
            float _NoiseScale;
            float _BumpStrength;
            half _Smoothness;
            half _UseVertexColor;
        CBUFFER_END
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
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "TacticalFog.hlsl"

            TEXTURE2D(_RockTex);
            TEXTURE2D(_GrassTex);
            TEXTURE2D(_DirtTex);
            SAMPLER(sampler_RockTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash(cell);
                float b = Hash(cell + float2(1, 0));
                float c = Hash(cell + float2(0, 1));
                float d = Hash(cell + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half3 Triplanar(TEXTURE2D_PARAM(tex, smp), float3 positionWS, float3 weights)
            {
                float3 p = positionWS * _Tiling;
                half3 x = SAMPLE_TEXTURE2D(tex, smp, p.zy).rgb;
                half3 y = SAMPLE_TEXTURE2D(tex, smp, p.xz).rgb;
                half3 z = SAMPLE_TEXTURE2D(tex, smp, p.xy).rgb;
                return x * weights.x + y * weights.y + z * weights.z;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = input.positionWS;
                float3 normalWS = normalize(input.normalWS);

                float3 weights = pow(abs(normalWS), 4.0);
                weights /= dot(weights, 1.0);

                float broad = ValueNoise(positionWS.xz * _NoiseScale);
                float fine = ValueNoise((positionWS.xz + positionWS.y) * 2.3);

                float grass, dirt, asphalt;
                if (_UseVertexColor > 0.5)
                {
                    grass = input.color.r;
                    dirt = input.color.g;
                    asphalt = input.color.b;
                }
                else
                {
                    float flatness = smoothstep(0.72, 0.92, normalWS.y);
                    grass = flatness * smoothstep(0.35, 0.65, broad);
                    dirt = flatness * (1.0 - grass);
                    asphalt = 0.0;
                }

                float strata = smoothstep(0.35, 0.75, 0.5 + 0.5 * sin(positionWS.y * 1.7 + broad * 6.0));
                half3 albedo = lerp(_RockColor.rgb, _StrataColor.rgb, (half)strata)
                               * Triplanar(TEXTURE2D_ARGS(_RockTex, sampler_RockTex), positionWS, weights);
                half3 grassColor = _GrassColor.rgb * Triplanar(TEXTURE2D_ARGS(_GrassTex, sampler_RockTex), positionWS, weights);
                half3 dirtColor = _DirtColor.rgb * Triplanar(TEXTURE2D_ARGS(_DirtTex, sampler_RockTex), positionWS, weights);
                albedo = lerp(albedo, grassColor, (half)saturate(grass));
                albedo = lerp(albedo, dirtColor, (half)saturate(dirt));
                albedo *= (half)lerp(0.82, 1.12, fine);

                // Yıpranmış asfalt: agrega lekeleri ve ince çatlak ağı.
                float crackNoise = ValueNoise(positionWS.xz * 0.9 + broad * 3.0);
                float crack = 1.0 - smoothstep(0.0, 0.025, abs(crackNoise - 0.5));
                half3 asphaltColor = _AsphaltColor.rgb * (half)lerp(0.8, 1.25, Hash(floor(positionWS.xz * 18.0)));
                asphaltColor *= (half)(1.0 - crack * 0.5);
                albedo = lerp(albedo, asphaltColor, (half)saturate(asphalt));

                // Ekran türevlerinden pürüz normali (teğet gerektirmez).
                float height = (fine + broad * 2.0 - crack * saturate(asphalt)) * _BumpStrength;
                float3 dpdx = ddx(positionWS);
                float3 dpdy = ddy(positionWS);
                float3 r1 = cross(dpdy, normalWS);
                float3 r2 = cross(normalWS, dpdx);
                float det = dot(dpdx, r1);
                float3 gradient = sign(det) * (ddx(height) * r1 + ddy(height) * r2);
                float3 bumped = abs(det) * normalWS - gradient;
                if (dot(bumped, bumped) > 1e-12) normalWS = normalize(bumped);

                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(positionWS);
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.smoothness = _Smoothness;
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.normalTS = half3(0, 0, 1);

                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = ApplyTacticalFog(color.rgb, positionWS);
                return color;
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
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirection = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirection = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return positionCS;
            }

            half4 ShadowFrag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half DepthFrag(float4 positionCS : SV_POSITION) : SV_Target
            {
                return positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings NormalsVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 NormalsFrag(Varyings input) : SV_Target
            {
                return half4(normalize(input.normalWS), 0);
            }
            ENDHLSL
        }
    }

    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
