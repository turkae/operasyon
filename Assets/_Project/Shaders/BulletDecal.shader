Shader "JOAK/BulletDecal"
{
    Properties
    {
        [Enum(Metal,0,Glass,1,Ground,2)] _Type ("Yüzey", Float) = 0
        _HoleColor ("Delik", Color) = (0.015, 0.012, 0.01, 1)
        _RimColor ("Metal kenarı", Color) = (0.62, 0.63, 0.66, 1)
        _CrackColor ("Cam çatlağı", Color) = (0.86, 0.92, 0.95, 1)
        _DustColor ("Toprak", Color) = (0.20, 0.14, 0.09, 1)
        _Seed ("Tohum", Float) = 0
        _Fade ("Görünürlük", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-100" "RenderPipeline" = "UniversalPipeline"
               "IgnoreProjector" = "True" }

        Pass
        {
            Name "Decal"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "TacticalFog.hlsl"

            half4 _HoleColor;
            half4 _RimColor;
            half4 _CrackColor;
            half4 _DustColor;

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float, _Type)
                UNITY_DEFINE_INSTANCED_PROP(float, _Seed)
                UNITY_DEFINE_INSTANCED_PROP(float, _Fade)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float Hash(float n)
            {
                return frac(sin(n) * 43758.5453);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float type = UNITY_ACCESS_INSTANCED_PROP(Props, _Type);
                float seed = UNITY_ACCESS_INSTANCED_PROP(Props, _Seed);
                float fade = UNITY_ACCESS_INSTANCED_PROP(Props, _Fade);

                float2 p = input.uv * 2.0 - 1.0;
                float r = length(p);
                float turn = atan2(p.y, p.x) / 6.2831853 + 0.5;

                float sector = turn * 14.0;
                float ragged = lerp(Hash(floor(sector) + seed), Hash(fmod(floor(sector) + 1.0, 14.0) + seed), frac(sector));
                float aa = max(fwidth(r), 0.001);

                half4 color = half4(0, 0, 0, 0);
                if (type < 0.5)
                {
                    float holeRadius = 0.24 + ragged * 0.1;
                    float rimRadius = holeRadius + 0.16 + ragged * 0.08;
                    float hole = 1.0 - smoothstep(holeRadius - aa, holeRadius + aa, r);
                    float rim = 1.0 - smoothstep(rimRadius - aa, rimRadius + aa, r);
                    float shade = 0.7 + 0.3 * saturate(p.y * 2.0);
                    color = half4(_RimColor.rgb * (half)shade, (half)rim);
                    color.rgb = lerp(color.rgb, _HoleColor.rgb, (half)hole);
                }
                else if (type < 1.5)
                {
                    float spokes = turn * 9.0;
                    float index = fmod(floor(spokes), 9.0);
                    float offset = 0.25 + Hash(index + seed) * 0.5;
                    float wobble = sin(r * 17.0 + index * 3.0) * 0.012;
                    float across = abs(frac(spokes) - offset) * 6.2831853 / 9.0 * r + wobble;
                    float reach = 0.55 + Hash(index * 7.0 + seed) * 0.45;
                    float crack = (1.0 - smoothstep(0.004, 0.018, abs(across))) * step(r, reach);
                    float ring = (1.0 - smoothstep(0.006, 0.022, abs(r - 0.34 - ragged * 0.07))) * 0.7;
                    float haze = (1.0 - smoothstep(0.1, 0.26, r)) * 0.75;
                    float alpha = saturate(max(max(crack, ring), haze));
                    float hole = 1.0 - smoothstep(0.1 - aa, 0.1 + aa, r);
                    color = half4(_CrackColor.rgb, (half)alpha);
                    color = lerp(color, half4(_HoleColor.rgb, 1), (half)hole);
                }
                else
                {
                    float crater = 1.0 - smoothstep(0.15, 0.55 + ragged * 0.3, r);
                    float2 grain = floor(p * 9.0);
                    float splatter = step(0.86, Hash(dot(grain, float2(12.9, 78.2)) + seed)) * (1.0 - smoothstep(0.5, 0.95, r));
                    color = half4(_DustColor.rgb, (half)saturate(crater + splatter * 0.8));
                    color.rgb = lerp(color.rgb, _HoleColor.rgb, (half)(1.0 - smoothstep(0.08, 0.3, r)));
                }

                Light mainLight = GetMainLight();
                float3 normalWS = normalize(input.normalWS);
                half3 lighting = SampleSH(normalWS) + mainLight.color * (half)saturate(dot(normalWS, mainLight.direction));
                color.rgb *= lighting;
                color.rgb = ApplyTacticalFog(color.rgb, input.positionWS);
                color.a *= (half)(fade * (1.0 - smoothstep(0.95, 1.0, r)));
                clip(color.a - 0.01);
                return color;
            }
            ENDHLSL
        }
    }
}
