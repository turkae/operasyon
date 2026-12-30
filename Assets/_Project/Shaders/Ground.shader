Shader "JOAK/Ground"
{
    Properties
    {
        [NoScaleOffset] _GrassMap ("Ot (A: yükseklik)", 2D) = "gray" {}
        [NoScaleOffset] _ForestMap ("Çam iğnesi zemini (A: yükseklik)", 2D) = "gray" {}
        [NoScaleOffset] _SoilMap ("Kızıl toprak (A: yükseklik)", 2D) = "gray" {}
        [NoScaleOffset] _RockMap ("Kaya (A: yükseklik)", 2D) = "gray" {}
        [NoScaleOffset] [Normal] _GrassNormal ("Ot normali", 2D) = "bump" {}
        [NoScaleOffset] [Normal] _ForestNormal ("İğne zemini normali", 2D) = "bump" {}
        [NoScaleOffset] [Normal] _SoilNormal ("Toprak normali", 2D) = "bump" {}
        [NoScaleOffset] [Normal] _RockNormal ("Kaya normali", 2D) = "bump" {}
        _Tiling ("1 / döşeme boyu: ot, iğne, toprak, kaya", Vector) = (0.2, 0.33, 0.25, 0.22)
        [Toggle] _RockBase ("Kaya nesnesi (taban katman kaya)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        LOD 200

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Tiling;
            half _RockBase;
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
            #include "Assets/_Project/Shaders/TacticalFog.hlsl"

            TEXTURE2D(_GrassMap); TEXTURE2D(_ForestMap); TEXTURE2D(_SoilMap); TEXTURE2D(_RockMap);
            TEXTURE2D(_GrassNormal); TEXTURE2D(_ForestNormal); TEXTURE2D(_SoilNormal); TEXTURE2D(_RockNormal);
            SAMPLER(sampler_GrassMap);

            // Köşe rengi: R toprak, G çam iğnesi, B kaya, A tarla karığı (1 = karık yok).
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
                float viewDistance = distance(positionWS, _WorldSpaceCameraPos);

                // Türevler dallanmadan önce alınır; katmanlar yalnız gerektiğinde örneklenir.
                float2 ground = positionWS.xz;
                float2 dx = ddx(ground);
                float2 dy = ddy(ground);
                float3 dx3 = ddx(positionWS);
                float3 dy3 = ddy(positionWS);

                half4 paint = input.color;
                half rock = _RockBase > 0.5 ? saturate(1.0 - paint.g - paint.b) : paint.b;
                half soil = _RockBase > 0.5 ? paint.b : paint.r;
                half forest = paint.g;
                rock = saturate(max(rock, smoothstep(0.80, 0.62, (half)normalWS.y)));
                half grass = saturate(1.0 - soil - forest - rock);

                // Büyük ölçekli leke: aynı dokunun geniş örneği tekrar hissini kırar.
                half macro = SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, ground * 0.013 + 0.37).a;
                half macroFine = SAMPLE_TEXTURE2D(_SoilMap, sampler_GrassMap, ground.yx * 0.041).a;

                half4 weights = half4(grass, forest, soil, rock);
                half4 albedoHeight[4];
                half3 normals[4];
                [unroll]
                for (int n = 0; n < 4; n++)
                {
                    albedoHeight[n] = half4(0, 0, 0, 0);
                    normals[n] = half3(0, 0, 1);
                }

                [branch] if (weights.x > 0.01)
                {
                    float2 uv = ground * _Tiling.x;
                    albedoHeight[0] = SAMPLE_TEXTURE2D_GRAD(_GrassMap, sampler_GrassMap, uv, dx * _Tiling.x, dy * _Tiling.x);
                    normals[0] = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(_GrassNormal, sampler_GrassMap, uv, dx * _Tiling.x, dy * _Tiling.x));
                }
                [branch] if (weights.y > 0.01)
                {
                    float2 uv = ground * _Tiling.y;
                    albedoHeight[1] = SAMPLE_TEXTURE2D_GRAD(_ForestMap, sampler_GrassMap, uv, dx * _Tiling.y, dy * _Tiling.y);
                    normals[1] = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(_ForestNormal, sampler_GrassMap, uv, dx * _Tiling.y, dy * _Tiling.y));
                }
                [branch] if (weights.z > 0.01)
                {
                    float2 uv = ground * _Tiling.z;
                    albedoHeight[2] = SAMPLE_TEXTURE2D_GRAD(_SoilMap, sampler_GrassMap, uv, dx * _Tiling.z, dy * _Tiling.z);
                    normals[2] = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(_SoilNormal, sampler_GrassMap, uv, dx * _Tiling.z, dy * _Tiling.z));
                }

                float3 rockNormal = normalWS;
                [branch] if (weights.w > 0.01)
                {
                    float3 blend = pow(abs(normalWS), 5.0);
                    blend /= dot(blend, float3(1, 1, 1));
                    float t = _Tiling.w;
                    float3 p = positionWS * t;
                    half4 sx = SAMPLE_TEXTURE2D_GRAD(_RockMap, sampler_GrassMap, p.zy, dx3.zy * t, dy3.zy * t);
                    half4 sy = SAMPLE_TEXTURE2D_GRAD(_RockMap, sampler_GrassMap, p.xz, dx3.xz * t, dy3.xz * t);
                    half4 sz = SAMPLE_TEXTURE2D_GRAD(_RockMap, sampler_GrassMap, p.xy, dx3.xy * t, dy3.xy * t);
                    albedoHeight[3] = sx * (half)blend.x + sy * (half)blend.y + sz * (half)blend.z;
                    half3 nx = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(_RockNormal, sampler_GrassMap, p.zy, dx3.zy * t, dy3.zy * t));
                    half3 ny = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(_RockNormal, sampler_GrassMap, p.xz, dx3.xz * t, dy3.xz * t));
                    half3 nz = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(_RockNormal, sampler_GrassMap, p.xy, dx3.xy * t, dy3.xy * t));
                    float3 wx = float3(0, nx.y, nx.x) + normalWS;
                    float3 wy = float3(ny.x, 0, ny.y) + normalWS;
                    float3 wz = float3(nz.x, nz.y, 0) + normalWS;
                    rockNormal = normalize(wx * blend.x + wy * blend.y + wz * blend.z);
                }

                // Yüksekliğe göre geçiş: ot, toprağın çukurlarından başlayarak yayılır.
                half4 heights = half4(albedoHeight[0].a, albedoHeight[1].a, albedoHeight[2].a, albedoHeight[3].a);
                half4 score = weights * (0.35 + heights);
                half top = max(max(score.x, score.y), max(score.z, score.w));
                score = max(score - (top - 0.22), 0.0) * step(0.01, weights);
                score /= max(dot(score, half4(1, 1, 1, 1)), 1e-4);

                half3 albedo = albedoHeight[0].rgb * score.x + albedoHeight[1].rgb * score.y
                             + albedoHeight[2].rgb * score.z + albedoHeight[3].rgb * score.w;
                half3 tangentNormal = normals[0] * score.x + normals[1] * score.y + normals[2] * score.z
                                    + half3(0, 0, 1) * score.w;

                // Ekili tarla: 1.4 m aralıklı sırtlar.
                half furrow = saturate(1.0 - paint.a);
                float ridge = positionWS.x * 4.488;
                float ridgeFade = saturate(1.5 - fwidth(ridge));
                albedo *= 1.0 - furrow * (half)ridgeFade * (0.32 - 0.32 * (half)sin(ridge));
                tangentNormal.x -= furrow * (half)(ridgeFade * cos(ridge)) * 0.55;

                albedo *= 0.62 + 0.5 * macro + 0.3 * macroFine;

                float strength = saturate(1.4 - viewDistance * 0.008);
                float3 groundNormal = normalize(float3(tangentNormal.x * strength, 0, tangentNormal.y * strength) + normalWS);
                normalWS = normalize(lerp(groundNormal, rockNormal, score.w));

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
                surface.smoothness = 0.08 + 0.12 * score.w;
                surface.occlusion = saturate(0.6 + 0.6 * dot(heights, score));
                surface.alpha = 1;
                surface.normalTS = half3(0, 0, 1);

                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = ApplyTacticalFog(color.rgb, positionWS);
                return half4(color.rgb, 1);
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
