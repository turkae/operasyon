#ifndef JOAK_SILHOUETTE_PASSES_INCLUDED
#define JOAK_SILHOUETTE_PASSES_INCLUDED

// Gölge, derinlik ve derinlik-normal geçişleri. JOAK_FOLIAGE tanımlıysa yaprak
// kesimi ve rüzgar da uygulanır; böylece gölge, görünen yaprakla birebir örtüşür.
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float3 _LightDirection;
float3 _LightPosition;

struct SilhouetteAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
#ifdef JOAK_FOLIAGE
    float2 uv : TEXCOORD0;
    half4 color : COLOR;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct SilhouetteVaryings
{
    float4 positionCS : SV_POSITION;
    float3 normalWS : TEXCOORD0;
#ifdef JOAK_FOLIAGE
    float2 uv : TEXCOORD1;
#endif
};

float3 SilhouettePosition(SilhouetteAttributes input)
{
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
#ifdef JOAK_FOLIAGE
    positionWS = ApplyWind(positionWS, input.color);
#endif
    return positionWS;
}

SilhouetteVaryings ShadowVert(SilhouetteAttributes input)
{
    SilhouetteVaryings output = (SilhouetteVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    float3 positionWS = SilhouettePosition(input);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 lightDirection = normalize(_LightPosition - positionWS);
#else
    float3 lightDirection = _LightDirection;
#endif
#ifdef JOAK_FOLIAGE
    normalWS = lightDirection; // küresel normaller yaprağı kaydırmasın
#endif
    float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
#if UNITY_REVERSED_Z
    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
#else
    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
#endif
    output.positionCS = positionCS;
    output.normalWS = normalWS;
#ifdef JOAK_FOLIAGE
    output.uv = input.uv;
#endif
    return output;
}

SilhouetteVaryings DepthVert(SilhouetteAttributes input)
{
    SilhouetteVaryings output = (SilhouetteVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    output.positionCS = TransformWorldToHClip(SilhouettePosition(input));
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
#ifdef JOAK_FOLIAGE
    output.uv = input.uv;
#endif
    return output;
}

void SilhouetteClip(SilhouetteVaryings input)
{
#ifdef JOAK_FOLIAGE
    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a - _Cutoff);
#endif
}

half4 ShadowFrag(SilhouetteVaryings input) : SV_Target
{
    SilhouetteClip(input);
    return 0;
}

half4 DepthFrag(SilhouetteVaryings input) : SV_Target
{
    SilhouetteClip(input);
    return half4(input.positionCS.z, 0, 0, 0);
}

half4 NormalsFrag(SilhouetteVaryings input) : SV_Target
{
    SilhouetteClip(input);
    return half4(normalize(input.normalWS), 0);
}

#endif
