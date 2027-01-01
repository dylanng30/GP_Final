// Mặt đất trong vùng mưa: các vũng nước nhỏ loang lổ với gợn sóng tròn lan ra từ chỗ giọt mưa rơi.
Shader "Game/SkillVFX/RainPuddle"
{
    Properties
    {
        _WaterColor ("Water Color", Color) = (0.16, 0.42, 0.72, 0.6)
        _RippleColor ("Ripple Color", Color) = (0.85, 0.97, 1, 0.9)
        _WetColor ("Wet Ground Color", Color) = (0.05, 0.14, 0.28, 0.28)
        _PuddleScale ("Puddle Scale", Float) = 0.75
        _PuddleCoverage ("Puddle Coverage", Range(0, 1)) = 0.5
        _RippleCells ("Ripple Cells Per Meter", Float) = 1.1
        _RippleSpeed ("Ripple Speed", Float) = 1.3
        _Fade ("Fade", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "RainPuddle"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _WaterColor;
                half4 _RippleColor;
                half4 _WetColor;
                float _PuddleScale;
                half _PuddleCoverage;
                float _RippleCells;
                float _RippleSpeed;
                half _Fade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 world : TEXCOORD1;
            };

            float2 Hash2(float2 p)
            {
                float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.xx + q.yz) * q.zy);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash2(i).x, Hash2(i + float2(1, 0)).x, f.x),
                            lerp(Hash2(i + float2(0, 1)).x, Hash2(i + float2(1, 1)).x, f.x), f.y);
            }

            float Ripples(float2 world)
            {
                float2 scaled = world * _RippleCells;
                float2 cell = floor(scaled);
                float result = 0.0;
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 id = cell + float2(x, y);
                        float2 random = Hash2(id);
                        float cycle = _Time.y * _RippleSpeed + random.x * 7.0;
                        float age = frac(cycle);
                        float2 center = id + 0.2 + 0.6 * Hash2(id + floor(cycle));
                        float ring = abs(length(scaled - center) - age * 0.75);
                        result = max(result, (1.0 - smoothstep(0.015, 0.06, ring)) * (1.0 - age));
                    }
                }
                return result;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv * 2.0 - 1.0;
                output.world = positionWS.xz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float distance = length(input.uv);
                half area = 1.0h - smoothstep(0.78, 1.0, distance + (Noise(input.world * 1.6) - 0.5) * 0.25);

                float shape = Noise(input.world * _PuddleScale + 3.7) * 0.75 + Noise(input.world * _PuddleScale * 2.7) * 0.25;
                float cut = 1.0 - _PuddleCoverage * _Fade;
                half puddle = smoothstep(cut - 0.02, cut + 0.03, shape + 0.1);
                half edge = puddle * (1.0h - smoothstep(cut + 0.03, cut + 0.08, shape + 0.1));

                half ripple = Ripples(input.world);
                half4 color = lerp(_WetColor, _WaterColor, puddle);
                half highlight = saturate(ripple * (0.35h + 0.65h * puddle) + edge * 0.35h);
                color = lerp(color, _RippleColor, highlight);
                color.a *= area * _Fade;
                return color;
            }
            ENDHLSL
        }
    }
}
