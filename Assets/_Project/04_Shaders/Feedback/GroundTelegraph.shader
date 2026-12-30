// Vùng cảnh báo dưới đất: hình tròn, hình quạt hoặc dải thẳng. _Progress chạy từ 0 đến 1 trong thời gian cast.
Shader "Game/Feedback/GroundTelegraph"
{
    Properties
    {
        _BaseColor ("Edge Color", Color) = (1, 0.25, 0.2, 1)
        _FillColor ("Fill Color", Color) = (1, 0.35, 0.25, 1)
        _Progress ("Progress", Range(0, 1)) = 0
        _EdgeWidth ("Edge Width", Range(0.01, 0.3)) = 0.06
        _BaseAlpha ("Base Alpha", Range(0, 1)) = 0.15
        _Fade ("Fade", Range(0, 1)) = 1
        [Enum(Circle,0,Cone,1,Line,2)] _Shape ("Shape", Float) = 0
        _HalfAngle ("Cone Half Angle (rad)", Range(0, 3.1416)) = 0.785
        _Size ("Quad Size (m)", Vector) = (2, 2, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Telegraph"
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
                half4 _BaseColor;
                half4 _FillColor;
                half _Progress;
                half _EdgeWidth;
                half _BaseAlpha;
                half _Fade;
                half _Shape;
                half _HalfAngle;
                float4 _Size;
            CBUFFER_END

            #define DEPTH_PULL 0.8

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

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);

                // Chỉ kéo độ sâu về phía camera: đường mòn, gạch lát không có collider vẫn không che mất vùng cảnh báo.
                float4 pulledCS = TransformWorldToHClip(positionWS + normalize(_WorldSpaceCameraPos - positionWS) * DEPTH_PULL);
                output.positionCS.z = pulledCS.z / pulledCS.w * output.positionCS.w;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float r;
                half edge;

                if (_Shape > 1.5h)
                {
                    // Dải thẳng: lấp từ chân người thi triển (uv.y = 0) ra đầu mút, viền dày đều theo mét.
                    r = input.uv.y;
                    float2 toEdge = (1.0 - abs(p)) * 0.5 * _Size.xy;
                    float border = min(toEdge.x, toEdge.y);
                    float width = _EdgeWidth * _Size.x * 0.5;
                    edge = 1.0h - smoothstep(width, width * 1.5, border);
                }
                else
                {
                    r = length(p);
                    clip(1.0 - r);
                    edge = smoothstep(1.0 - _EdgeWidth - 0.03, 1.0 - _EdgeWidth, r);

                    if (_Shape > 0.5h)
                    {
                        // Hình quạt mở quanh +uv.y. Khoảng cách tới hai cạnh bên cũng được viền sáng.
                        float side = _HalfAngle - abs(atan2(p.x, p.y));
                        clip(side);
                        half sideEdge = 1.0h - smoothstep(_EdgeWidth * 0.6, _EdgeWidth, side * r);
                        edge = max(edge, sideEdge);
                    }
                }

                half inside = 1.0h - smoothstep(_Progress - 0.015, _Progress, r);
                half front = smoothstep(_Progress - 0.08, _Progress, r) * inside;
                half pulse = 0.75h + 0.25h * sin(_Time.y * 18.0);

                half alpha = _BaseAlpha + inside * 0.22h + front * 0.45h + edge * 0.85h * pulse;
                half3 color = lerp(_FillColor.rgb, _BaseColor.rgb, saturate(edge + front));
                return half4(color, saturate(alpha) * _BaseColor.a * _Fade);
            }
            ENDHLSL
        }
    }
}
