// Lớp khiên nước quanh nhân vật: trong suốt, viền sáng, các dải nước xoáy chạy liên tục. _Dissolve = 1 là tan hết.
Shader "Game/SkillVFX/WaterShield"
{
    Properties
    {
        _DeepColor ("Deep Color", Color) = (0.05, 0.35, 0.85, 1)
        _FoamColor ("Foam Color", Color) = (0.75, 0.97, 1, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.2
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.2
        _SwirlSpeed ("Swirl Speed", Float) = 0.35
        _SwirlBands ("Swirl Bands", Float) = 3
        _Wobble ("Wobble", Range(0, 0.2)) = 0.035
        _Dissolve ("Dissolve", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "WaterShield"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _FoamColor;
                half _Opacity;
                half _RimPower;
                float _SwirlSpeed;
                float _SwirlBands;
                half _Wobble;
                half _Dissolve;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 directionOS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
            };

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                    lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y),
                    f.z);
            }

            // Xoay quanh trục đứng, phần cao xoay nhiều hơn nên dải nước nghiêng thành xoắn ốc.
            float3 Swirl(float3 p, float angle)
            {
                float s, c;
                sincos(angle, s, c);
                return float3(c * p.x - s * p.z, p.y, s * p.x + c * p.z);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 direction = normalize(input.positionOS.xyz);
                float wave = Noise(Swirl(direction, _Time.y * 1.5) * 3.0 + _Time.y) - 0.5;
                float3 positionOS = input.positionOS.xyz * (1.0 + wave * _Wobble * 2.0);

                float3 positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.directionOS = direction;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.directionOS);
                float time = _Time.y * _SwirlSpeed * 6.2831853;
                float3 swirled = Swirl(direction, time + direction.y * 2.4);

                float flow = Noise(swirled * 2.5) * 0.65 + Noise(swirled * 6.0 + 7.3) * 0.35;
                float stripe = abs(frac(direction.y * _SwirlBands * 0.5 + flow * 0.9) - 0.5) * 2.0;
                half band = smoothstep(0.80, 0.90, stripe);
                half sheen = smoothstep(0.45, 0.85, stripe) * 0.25h;

                half ndv = saturate(dot(normalize(input.normalWS), normalize(input.viewDirWS)));
                half rim = pow(1.0h - ndv, _RimPower);

                half foam = saturate(band * 0.55h + sheen + rim * 0.85h);
                half3 color = lerp(_DeepColor.rgb, _FoamColor.rgb, foam);
                half alpha = saturate(_Opacity + band * 0.35h + sheen * 0.5h + rim * 0.7h);

                // Tan từ trên xuống, mép tan có viền bọt.
                float threshold = _Dissolve * 1.5 - 0.25;
                float edge = Noise(direction * 5.0) * 0.45 + (1.0 - (direction.y * 0.5 + 0.5)) * 0.55 - threshold;
                clip(edge);
                half froth = (1.0h - smoothstep(0.0, 0.08, edge)) * step(0.001h, _Dissolve);
                color = lerp(color, _FoamColor.rgb, froth);
                alpha = saturate(alpha + froth * 0.6h);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
