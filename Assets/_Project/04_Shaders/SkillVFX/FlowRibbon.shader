// Dải năng lượng chạy dọc theo mesh: lưỡi kiếm khí (cộng màu) và dòng nước xoáy (trong suốt).
// UV: u dọc theo dải, v từ mép trong (0) tới mép ngoài (1). _Reveal quét dải hiện dần, _Fade làm tan.
Shader "Game/SkillVFX/FlowRibbon"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color", Color) = (1, 1, 0.9, 1)
        [HDR] _EdgeColor ("Edge Color", Color) = (1, 0.65, 0.1, 1)
        _OuterEdge ("Outer Edge Only", Range(0, 1)) = 1
        _EdgeSharpness ("Edge Sharpness", Range(1, 16)) = 5
        _BodyAlpha ("Body Alpha", Range(0, 1)) = 0.35
        _StreakScale ("Streak Scale (along, across)", Vector) = (3, 9, 0, 0)
        _ScrollSpeed ("Scroll Speed", Float) = 2.5
        _Reveal ("Reveal", Range(0, 1)) = 1
        _Fade ("Fade", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (One = additive, OneMinusSrcAlpha = alpha)", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "FlowRibbon"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha [_DstBlend]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _EdgeColor;
                float4 _StreakScale;
                half _OuterEdge;
                half _EdgeSharpness;
                half _BodyAlpha;
                float _ScrollSpeed;
                half _Reveal;
                half _Fade;
                float _DstBlend;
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
            };

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float u = input.uv.x;
                float v = input.uv.y;
                float2 flow = float2(u * _StreakScale.x - _Time.y * _ScrollSpeed, v * _StreakScale.y);
                half streak = Noise(flow) * 0.6h + Noise(flow * float2(2.1, 2.3) + 5.1) * 0.4h;

                half outer = pow(saturate(v), _EdgeSharpness);
                half both = pow(saturate(abs(v * 2.0 - 1.0)), _EdgeSharpness);
                half edge = lerp(both, outer, _OuterEdge);

                half body = _BodyAlpha * lerp(1.0h, v, _OuterEdge) * (0.35h + 1.3h * streak);
                half shape = saturate(edge + body);
                half hot = saturate(edge * 1.2h + smoothstep(0.62h, 0.85h, streak) * 0.5h);

                // Mép quét hiện dần, hai đầu dải thuôn mờ, và tan theo vệt khi _Fade giảm.
                half reveal = 1.0h - smoothstep(_Reveal * 1.15 - 0.15, _Reveal * 1.15, u);
                half ends = smoothstep(0.0, 0.08, u) * smoothstep(0.0, 0.08, 1.0 - u);
                half dissolve = smoothstep(0.0h, 0.35h, _Fade * 1.35h - (1.0h - streak) * (1.0h - _Fade));

                half4 color = lerp(_EdgeColor, _CoreColor, hot);
                color.a *= shape * reveal * ends * dissolve * saturate(_Fade * 2.0h);
                return color;
            }
            ENDHLSL
        }
    }
}
