// Dải nước mảnh chạy theo đường cong của sóng, luôn quay mặt về camera.
// Dữ liệu mesh: position = tâm dải, tangent = hướng chảy, uv0 = (dọc dải 0-1, mép -1/1), uv1 = (mét dọc sóng, nửa bề rộng), uv2 = (seed, u của sóng chính).
Shader "Game/VFX/WaterSurfRibbon"
{
    Properties
    {
        [HDR] _Color ("Water", Color) = (0.03, 0.42, 0.95, 1)
        [HDR] _FoamColor ("Highlight", Color) = (0.55, 0.88, 1, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.75
        _Glow ("Glow", Range(0, 4)) = 1
        _NoiseTex ("Noise (RG flow, B ridge)", 2D) = "gray" {}
        _Break ("Break Up", Range(0, 1)) = 0.5

        [HideInInspector] _Presence ("Presence", Range(0, 1)) = 1
        [HideInInspector] _Intensity ("Intensity", Float) = 1
        [HideInInspector] _Phase ("Flow Phase (m)", Float) = 0
        [HideInInspector] _Bend ("Turn Bend (m)", Float) = 0
        [HideInInspector] _GlowScale ("Glow Scale", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+1" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Ribbon"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "WaterSurfCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _FoamColor;
                float4 _NoiseTex_ST;
                half _Opacity;
                half _Glow;
                half _Break;
                float _Presence;
                float _Intensity;
                float _Phase;
                float _Bend;
                float _GlowScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 metric : TEXCOORD1;
                float2 seed : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                float2 seed : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 p = DeformWater(input.positionOS.xyz, input.seed.y, input.metric.x, _Phase, _Bend, _Presence, _Intensity);
                // Mỗi dải lượn riêng một chút quanh sóng chính.
                p += float3(0.6, 1.0, 0.0) * (sin(input.metric.x * 4.0 - _Phase * 2.6 + input.seed.x) * 0.035 * input.uv.x);

                float3 positionWS = TransformObjectToWorld(p);
                float3 tangentWS = TransformObjectToWorldDir(input.tangentOS.xyz);
                float3 sideWS = SafeNormalize(cross(tangentWS, GetWorldSpaceViewDir(positionWS)));
                positionWS += sideWS * (input.uv.y * input.metric.y);

                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = float4(input.uv, input.metric);
                output.seed = input.seed;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float edge = abs(input.uv.y);
                float s = input.uv.z;
                float flow = (s - _Phase * 1.25) * 0.42;
                half3 noise = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(flow, input.uv.y * 0.07 + input.seed.x * 0.31)).rgb;

                // Nét nước thon hai đầu, đứt đoạn theo dòng chảy.
                float width = 0.55 + 0.45 * noise.g;
                width *= smoothstep(_Break * 0.52, _Break * 0.52 + 0.16, noise.r);
                width *= saturate((_Presence * 1.25 - input.seed.y) * 4.0) * _Presence;

                float gap = width - edge;
                float aa = max(fwidth(gap), 1e-4);
                half mask = saturate(gap / aa + 0.5);

                half highlight = smoothstep(0.62, 0.15, edge / max(width, 0.02)) * 0.75 + noise.b * 0.25;
                half3 color = lerp(_Color.rgb, _FoamColor.rgb, saturate(highlight));
                half alpha = _Opacity * mask * smoothstep(0.0, 0.3, width);
                half3 emission = color * (0.20 + 0.35 * highlight) * _Glow * _GlowScale;
                return half4((color + emission) * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
