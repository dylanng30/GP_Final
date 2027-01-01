// Mặt đất nứt phát sáng quanh chân boss cuồng nộ. Vết nứt tính theo tọa độ thế giới nên đứng yên khi boss bước đi,
// chỉ vùng sáng hình tròn di chuyển theo.
Shader "Game/SkillVFX/RageGround"
{
    Properties
    {
        [HDR] _CrackColor ("Crack Color", Color) = (2.4, 0.7, 0.12, 1)
        _CharColor ("Char Color", Color) = (0.06, 0.03, 0.03, 0.55)
        _CellScale ("Cells Per Meter", Float) = 0.9
        _CrackWidth ("Crack Width", Range(0.01, 0.3)) = 0.07
        _PulseSpeed ("Pulse Speed", Float) = 5
        _Fade ("Fade", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "RageGround"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CrackColor;
                half4 _CharColor;
                float _CellScale;
                half _CrackWidth;
                float _PulseSpeed;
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

            // Khoảng cách tới biên ô Voronoi gần nhất.
            float CellBorder(float2 p)
            {
                float2 cell = floor(p);
                float2 local = frac(p);
                float2 nearestOffset = 0;
                float2 nearest = 0;
                float best = 8.0;
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 offset = float2(x, y);
                        float2 delta = offset + Hash2(cell + offset) - local;
                        float d = dot(delta, delta);
                        if (d < best)
                        {
                            best = d;
                            nearest = delta;
                            nearestOffset = offset;
                        }
                    }
                }

                float border = 8.0;
                for (int j = -1; j <= 1; j++)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 offset = nearestOffset + float2(i, j);
                        float2 delta = offset + Hash2(cell + offset) - local;
                        float2 between = delta - nearest;
                        if (dot(between, between) > 0.0001) border = min(border, dot(0.5 * (nearest + delta), normalize(between)));
                    }
                }
                return border;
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
                float radius = length(input.uv);
                half area = (1.0h - smoothstep(0.35, 1.0, radius)) * _Fade;
                float border = CellBorder(input.world * _CellScale);
                half width = _CrackWidth * (0.35h + 0.65h * area);
                half crack = 1.0h - smoothstep(width * 0.4h, width, border);
                half glow = 1.0h - smoothstep(0.0h, width * 4.0h, border);
                half pulse = 0.7h + 0.3h * sin(_Time.y * _PulseSpeed - radius * 4.0);

                half3 color = _CrackColor.rgb * (crack + glow * glow * 0.25h) * pulse * area;
                half alpha = _CharColor.a * area;
                return half4(color + _CharColor.rgb * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
