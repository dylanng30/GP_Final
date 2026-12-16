// Lọn tóc lửa stylized: mesh khối, tô màu kiểu vẽ tay (chân trắng vàng -> cam -> ngọn đỏ cam) với vệt lửa sáng bên trong.
// Dữ liệu mesh: uv0 = (góc quanh lọn, vị trí 0 gốc - 1 ngọn), uv1 = gốc lọn, uv2 = (phase, random), tangent = hướng lắc ngang.
Shader "Game/VFX/FireLocks"
{
    Properties
    {
        [HDR] _BaseColor0 ("Root", Color) = (1, 0.88, 0.48, 1)
        [HDR] _BaseColor1 ("Low", Color) = (1, 0.52, 0.10, 1)
        [HDR] _BaseColor2 ("Mid", Color) = (1, 0.24, 0.025, 1)
        [HDR] _BaseColor3 ("Tip", Color) = (0.86, 0.07, 0.012, 1)
        _Brightness ("Brightness", Range(0, 4)) = 1.05
        _InnerStrength ("Inner Flame Strength", Range(0, 1)) = 0.30
        _EdgeStrength ("Edge Darkening", Range(0, 1)) = 0.18

        [Header(Motion)]
        _SwayAmount ("Sway (m)", Range(0, 0.15)) = 0.035
        _SwaySpeed ("Sway Speed", Float) = 5
        _StretchAmount ("Stretch", Range(0, 0.6)) = 0.16
        _Wind ("Wind (object space, m)", Vector) = (0, 0, 0, 0)
        _Grow ("Grow (driven by FireIntensity)", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Back
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor0;
            half4 _BaseColor1;
            half4 _BaseColor2;
            half4 _BaseColor3;
            half _Brightness;
            half _InnerStrength;
            half _EdgeStrength;
            float _SwayAmount;
            float _SwaySpeed;
            float _StretchAmount;
            float4 _Wind;
            float _Grow;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
            float3 root : TEXCOORD1;
            float2 seed : TEXCOORD2;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float4 data : TEXCOORD2; // x = góc, y = dọc lọn, z = phase, w = random
        };

        float3 Animate(Attributes input)
        {
            float v = input.uv.y;
            float phase = input.seed.x;
            float time = _Time.y * _SwaySpeed * (0.85 + 0.3 * input.seed.y);

            // Co giãn chiều dài từng lọn lệch pha nhau; gốc luôn dính vào tóc.
            float stretch = 1.0 + _StretchAmount * (sin(time * 0.9 + phase) * 0.6 + sin(time * 1.7 + phase * 2.3) * 0.4) * v;
            float3 p = input.root + (input.positionOS.xyz - input.root) * stretch * _Grow;

            // Sóng chạy từ gốc lên ngọn, biên độ tăng dần về ngọn.
            float bend = v * v;
            float wave = sin(v * 5.0 - time + phase) + 0.4 * sin(v * 9.0 - time * 1.8 + phase * 1.7);
            p += input.tangentOS.xyz * (wave * _SwayAmount * bend * _Grow);
            p += _Wind.xyz * bend;
            return p;
        }

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(Animate(input));
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.data = float4(input.uv, input.seed);
            return output;
        }

        half3 Ramp(half t)
        {
            half3 c = lerp(_BaseColor0.rgb, _BaseColor1.rgb, smoothstep(0.02, 0.26, t));
            c = lerp(c, _BaseColor2.rgb, smoothstep(0.24, 0.58, t));
            return lerp(c, _BaseColor3.rgb, smoothstep(0.58, 1.0, t));
        }
        ENDHLSL

        Pass
        {
            Name "Locks"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half4 Frag(Varyings input) : SV_Target
            {
                half3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                half3 normal = normalize(input.normalWS);
                half3 viewRight = UNITY_MATRIX_V[0].xyz;
                float v = input.data.y;
                float phase = input.data.z;

                // Tọa độ ngang nhìn từ camera: 0 giữa lọn, ±1 ở mép.
                half across = dot(normal, viewRight);
                half facing = saturate(dot(normal, viewDir));

                // Vệt lửa sáng bên trong: một ngọn lửa nhỏ hơn, uốn lượn, mép gọn kiểu vẽ tay.
                float flow = _Time.y * _SwaySpeed * 0.55;
                half center = 0.30 * sin(v * 6.5 - flow + phase);
                half width = 0.62 * saturate(1.0 - v * 1.45) + 0.04;
                half inner = 1.0 - smoothstep(width - 0.10, width + 0.06, abs(across - center));
                inner *= 1.0 - smoothstep(0.48, 0.70, v);

                half edge = pow(1.0 - facing, 2.0);
                half t = v * 0.98 + 0.10 - inner * _InnerStrength * (0.35 + v) + edge * _EdgeStrength * smoothstep(0.05, 0.3, v);
                half3 color = Ramp(saturate(t)) * _Brightness;
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepth

            half FragDepth(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
