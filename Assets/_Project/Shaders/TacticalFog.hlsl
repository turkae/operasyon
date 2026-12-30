#ifndef JOAK_TACTICAL_FOG_INCLUDED
#define JOAK_TACTICAL_FOG_INCLUDED

// AtmosphereController tarafından yazılan global değerler.
float4 _TacticalFogColor;
float4 _TacticalFogSunColor;
float4 _TacticalFogParams; // x: yoğunluk, y: yükseklik azalımı, z: taban yüksekliği, w: başlangıç mesafesi

// Üstel yükseklik sisi: ışın boyunca yoğunluk integrali.
half TacticalFogAmount(float3 positionWS)
{
    float3 ray = positionWS - _WorldSpaceCameraPos;
    float distanceToPoint = length(ray);
    float travelled = max(distanceToPoint - _TacticalFogParams.w, 0.0);
    float falloff = max(_TacticalFogParams.y, 0.0001);
    float atCamera = _TacticalFogParams.x * exp(-clamp(falloff * (_WorldSpaceCameraPos.y - _TacticalFogParams.z), -4.0, 20.0));
    float slope = clamp(falloff * ray.y, -20.0, 20.0);
    float integral = abs(slope) > 0.001 ? (1.0 - exp(-slope)) / slope : 1.0;
    return (half)saturate(1.0 - exp(-atCamera * integral * travelled));
}

half3 ApplyTacticalFog(half3 color, float3 positionWS)
{
    float3 viewDir = normalize(positionWS - _WorldSpaceCameraPos);
    half sunAmount = (half)pow(saturate(dot(viewDir, _MainLightPosition.xyz)), 6.0);
    half3 fogColor = lerp(_TacticalFogColor.rgb, _TacticalFogSunColor.rgb, sunAmount);
    return lerp(color, fogColor, TacticalFogAmount(positionWS));
}

#endif
