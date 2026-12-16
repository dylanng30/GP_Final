// Vỏ lửa bọc kín mũ tóc: lớp nền đục nằm dưới các particle, để khe hở giữa các ngọn lửa vẫn là lửa chứ không phải tóc.
Shader "Game/VFX/FireShell"
{
    Properties
    {
        [NoScaleOffset] _NoiseA ("Noise A (cells)", 2D) = "gray" {}
        [NoScaleOffset] _NoiseB ("Noise B (flow)", 2D) = "gray" {}
        [HDR] _HotColor ("Hot", Color) = (1, 0.55, 0.05, 1)
        [HDR] _MidColor ("Mid", Color) = (1, 0.2, 0.01, 1)
        [HDR] _DeepColor ("Deep", Color) = (0.75, 0.04, 0.003, 1)
        _Brightness ("Brightness", Range(0, 4)) = 1.1
        _Scale ("Noise Scale", Float) = 3.2
        _Speed ("Rise Speed", Float) = 0.9
        _Displace ("Displace (m)", Range(0, 0.06)) = 0.018
        _DepthBias ("Depth Bias (m)", Range(0, 0.08)) = 0
        _Burn ("Burn (0 = off, 1 = full)", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_NoiseA);
        TEXTURE2D(_NoiseB);
        SAMPLER(sampler_NoiseA);

        CBUFFER_START(UnityPerMaterial)
            half4 _HotColor;
            half4 _MidColor;
            half4 _DeepColor;
            half _Brightness;
            float _Scale;
            float _Speed;
            float _Displace;
            float _DepthBias;
            half _Burn;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 loose : TEXCOORD0; // x = mức ưu tiên độ sâu, 0..1 (mesh không có UV thì = 0)
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionOS : TEXCOORD0;
            float3 normalOS : TEXCOORD1;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            float3 p = input.positionOS.xyz;
            float wave = sin(p.y * 38.0 - _Time.y * 9.0 + p.x * 21.0) + sin(p.z * 27.0 - _Time.y * 6.5 + p.y * 17.0);
            p += input.normalOS * (_Displace * (0.5 + 0.25 * wave));
            float3 positionWS = TransformObjectToWorld(p);
            output.positionCS = TransformWorldToHClip(positionWS);
            // Tóc gáy skin một phần vào Neck/UpperChest nên có thể trồi qua vỏ: chỉ kéo độ sâu về phía camera, giữ nguyên hình.
            float4 pulled = TransformWorldToHClip(positionWS + normalize(GetWorldSpaceViewDir(positionWS)) * (_DepthBias * input.loose.x));
            output.positionCS.z = pulled.z / pulled.w * output.positionCS.w;
            output.positionOS = input.positionOS.xyz;
            output.normalOS = input.normalOS;
            return output;
        }

        // Chiếu theo 3 trục vì mesh không cần UV; hai mặt đứng cuộn lên trên.
        half SampleFlow(TEXTURE2D_PARAM(tex, samp), float3 p, half3 w, float scale, float speed)
        {
            float rise = _Time.y * speed;
            half x = SAMPLE_TEXTURE2D(tex, samp, float2(p.z, p.y * 0.6) * scale - float2(0.0, rise)).r;
            half y = SAMPLE_TEXTURE2D(tex, samp, p.xz * scale + float2(rise * 0.3, rise * 0.2)).r;
            half z = SAMPLE_TEXTURE2D(tex, samp, float2(p.x, p.y * 0.6) * scale - float2(0.0, rise)).r;
            return x * w.x + y * w.y + z * w.z;
        }

        half2 Flow(Varyings input)
        {
            half3 w = pow(abs(normalize(input.normalOS)), 3.0);
            w /= w.x + w.y + w.z;
            half a = SampleFlow(TEXTURE2D_ARGS(_NoiseA, sampler_NoiseA), input.positionOS, w, _Scale, _Speed);
            half b = SampleFlow(TEXTURE2D_ARGS(_NoiseB, sampler_NoiseA), input.positionOS + a * 0.03, w, _Scale * 0.7, _Speed * 0.6);
            // Cháy lan/tắt dần theo noise khi FireIntensity về 0.
            clip(_Burn - b * 0.95 - 0.001);
            return half2(a, b);
        }
        ENDHLSL

        Pass
        {
            Name "Shell"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half4 Frag(Varyings input) : SV_Target
            {
                half2 n = Flow(input);
                half heat = saturate(n.x * 0.75 + n.y * 0.55);
                half3 color = lerp(_DeepColor.rgb, _MidColor.rgb, smoothstep(0.1, 0.45, heat));
                color = lerp(color, _HotColor.rgb, smoothstep(0.45, 0.85, heat));
                return half4(color * _Brightness, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepth

            half FragDepth(Varyings input) : SV_Target
            {
                Flow(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
