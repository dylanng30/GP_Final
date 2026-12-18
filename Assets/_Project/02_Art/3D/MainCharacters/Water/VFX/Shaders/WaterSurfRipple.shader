// Vòng gợn nước đồng tâm dưới chân sóng, lan ra và mờ dần. Dùng trên quad nằm ngang, uv 0-1.
Shader "Game/VFX/WaterSurfRipple"
{
    Properties
    {
        [HDR] _Color ("Ring", Color) = (0.10, 0.48, 1, 1)
        [HDR] _PoolColor ("Pool Glow", Color) = (0.01, 0.09, 0.45, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.4
        _Pool ("Pool Strength", Range(0, 1)) = 0.28
        _Rings ("Ring Count", Range(1, 12)) = 5
        _Thickness ("Ring Thickness", Range(0.01, 0.5)) = 0.06
        _Speed ("Expand Speed", Range(0, 3)) = 0.55
        _Distortion ("Distortion", Range(0, 0.3)) = 0.03
        _NoiseTex ("Noise (RG flow, B ridge)", 2D) = "gray" {}

        [HideInInspector] _Presence ("Presence", Range(0, 1)) = 1
        [HideInInspector] _GlowScale ("Glow Scale", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-1" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Ripple"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "WaterSurfCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _PoolColor;
                float4 _NoiseTex_ST;
                half _Opacity;
                half _Pool;
                float _Rings;
                float _Thickness;
                float _Speed;
                float _Distortion;
                float _Presence;
                float _GlowScale;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.uv = uv * 2.0 - 1.0;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv;
                half2 noise = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p * 0.35 + _Time.y * 0.03).rg - 0.5;
                // Méo bằng sóng sin để vòng luôn trơn; noise chỉ dùng cho độ sáng.
                float angle = atan2(p.y, p.x);
                float r = length(p);
                r += (sin(angle * 3.0 + _Time.y * 0.9 + r * 5.0) + 0.6 * sin(angle * 5.0 - _Time.y * 0.7 + r * 8.0)) * _Distortion * r;

                float wave = r * _Rings - _Time.y * _Speed;
                float d = abs(frac(wave) - 0.5) * 2.0;
                float ringSeed = Hash11(floor(wave) + 3.0);
                // Vòng càng xa tâm càng mảnh và mờ.
                float thickness = _Thickness * (0.6 + 0.8 * ringSeed) * lerp(1.2, 0.45, saturate(r));
                float aa = fwidth(wave) * 2.0;
                half ring = 1.0 - smoothstep(thickness, thickness + aa + 0.05, d);
                ring *= 0.55 + 0.45 * saturate(0.5 + noise.y * 3.0);

                half fade = smoothstep(1.0, 0.35, r) * smoothstep(0.04, 0.2, r);
                half pool = smoothstep(0.85, 0.0, r) * _Pool;
                half ringAlpha = ring * fade * _Opacity;

                half presence = _Presence * smoothstep(1.0, 0.9, length(p));
                half3 color = _Color.rgb * ringAlpha * (0.75 + 0.45 * _GlowScale) + _PoolColor.rgb * pool;
                half alpha = saturate(ringAlpha * 0.6 + pool * 0.55);
                return half4(color * presence, alpha * presence);
            }
            ENDHLSL
        }
    }
}
