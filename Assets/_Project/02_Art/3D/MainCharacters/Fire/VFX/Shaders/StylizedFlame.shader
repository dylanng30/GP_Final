// Lửa stylized cho Particle System.
// Texture là dữ liệu (không phải màu): R = độ "dày" từ viền vào lõi, G = chiều cao trong ngọn lửa (0 gốc - 1 ngọn).
// Màu lấy theo nhiệt độ: lõi vàng -> cam -> đỏ cam ở ngọn. Alpha của hạt dùng để ăn mòn viền nên hạt tan ra chứ không mờ phẳng.
Shader "Game/VFX/StylizedFlame"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Flame Flipbook (R thickness, G height)", 2D) = "white" {}
        [HDR] _CoreColor ("Core", Color) = (1, 0.6, 0.07, 1)
        [HDR] _MidColor ("Mid", Color) = (1, 0.17, 0.008, 1)
        [HDR] _TipColor ("Tip", Color) = (0.85, 0.03, 0.002, 1)
        _Brightness ("Brightness", Range(0, 4)) = 1.2
        _HeatBias ("Heat Bias", Range(-1, 1)) = 0
        _AgeCooling ("Age Cooling", Range(0, 1)) = 0.35
        _EdgeSoftness ("Edge Softness", Range(0.01, 0.6)) = 0.14
        _Opacity ("Opacity", Range(0, 1)) = 0.95
        _Additive ("Additive Amount", Range(0, 1)) = 0.2
        _BaseFade ("Base Fade", Range(0.001, 0.5)) = 0.2
        _DepthPull ("Depth Pull (m)", Range(0, 0.5)) = 0.12
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "Flame"
            Tags { "LightMode" = "UniversalForward" }
            // Premultiplied: _Additive chỉnh liên tục giữa alpha blend (0) và additive (1).
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _MidColor;
                half4 _TipColor;
                half _Brightness;
                half _HeatBias;
                half _AgeCooling;
                half _EdgeSoftness;
                half _Opacity;
                half _Additive;
                half _BaseFade;
                float _DepthPull;
            CBUFFER_END

            // Khớp với Custom Vertex Streams: Position, Color, UV, UV2, AnimBlend, AgePercent.
            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float2 anim : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                half2 anim : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionVS = TransformWorldToView(TransformObjectToWorld(input.positionOS.xyz));
                output.positionCS = TransformWViewToHClip(positionVS);
                // Chỉ kéo độ sâu về phía camera (vị trí trên màn hình giữ nguyên) để hộp sọ cong không cắt mất
                // ngọn lửa mọc sát tóc. Giá trị nhỏ hơn nhiều so với đầu nên lửa sau gáy vẫn bị mặt che đúng.
                float4 pulled = TransformWViewToHClip(positionVS + float3(0.0, 0.0, _DepthPull));
                output.positionCS.z = pulled.z / pulled.w * output.positionCS.w;
                output.color = input.color;
                output.uv = input.uv;
                output.anim = input.anim;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half2 a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv.xy).rg;
                half2 b = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv.zw).rg;
                half2 flame = lerp(a, b, input.anim.x);

                // Ăn mòn từ ngoài vào, phần ngọn tan trước phần gốc.
                half erode = (1.0h - input.color.a) * (0.75h + 0.5h * flame.g);
                half body = flame.r - erode;
                half mask = smoothstep(0.0h, _EdgeSoftness, body);
                clip(mask - 0.004h);

                half heat = saturate(body * 1.15h + (0.55h - flame.g) * 0.75h - input.anim.y * _AgeCooling + _HeatBias);
                half3 color = lerp(_TipColor.rgb, _MidColor.rgb, smoothstep(0.05h, 0.45h, heat));
                color = lerp(color, _CoreColor.rgb, smoothstep(0.45h, 0.9h, heat));
                color *= input.color.rgb * _Brightness;

                // Gốc lửa hòa vào tóc thay vì lộ chân cứng.
                half alpha = mask * _Opacity * smoothstep(0.03h, 0.03h + _BaseFade, flame.g);
                return half4(color * alpha, alpha * (1.0h - _Additive));
            }
            ENDHLSL
        }
    }
}
