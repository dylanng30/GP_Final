// Lớp phủ giận dữ của boss, vẽ thêm một lượt lên model. Da sạm đen lại như bị nung, trên đó có ba phần phát sáng:
// vùng màu nóng có sẵn trong texture (vết nứt dung nham, râu, mắt) tự phát sáng, lửa bò dọc thân, và viền sáng.
// _Rage = 0 thì không thấy gì.
Shader "Game/Feedback/RageOverlay"
{
    Properties
    {
        _BaseMap ("Base Map (của model)", 2D) = "black" {}
        _Rage ("Rage", Range(0, 1)) = 0
        [HDR] _HotColor ("Hot Area Color", Color) = (2.2, 0.9, 0.2, 1)
        _HotKey ("Hot Key Color", Color) = (1, 0.65, 0.15, 1)
        _HotRange ("Hot Key Range", Range(0.02, 1)) = 0.35
        [HDR] _FlameColor ("Flame Color", Color) = (1.6, 0.35, 0.06, 1)
        _Char ("Char Darkening", Range(0, 1)) = 0.5
        _FlameScale ("Flame Scale", Float) = 3.4
        _FlameSpeed ("Flame Speed", Float) = 1.6
        _FlameAmount ("Flame Amount", Range(0, 1)) = 0.45
        [HDR] _RimColor ("Rim Color", Color) = (1.4, 0.25, 0.05, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.6
        _PulseSpeed ("Pulse Speed", Float) = 3
        _PulseAmount ("Pulse Amount", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "RageOverlay"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _HotColor;
                half4 _HotKey;
                half4 _FlameColor;
                half4 _RimColor;
                half _Rage;
                half _Char;
                half _HotRange;
                float _FlameScale;
                float _FlameSpeed;
                half _FlameAmount;
                half _RimPower;
                float _PulseSpeed;
                half _PulseAmount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 pivotOffset : TEXCOORD3;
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

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                // Lấy vị trí so với gốc model để lửa không trôi ngược khi boss chạy.
                output.pivotOffset = output.positionWS - float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half pulse = 1.0h - _PulseAmount * (0.5h + 0.5h * sin(_Time.y * _PulseSpeed));

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half keyDistance = distance(albedo, _HotKey.rgb);
                half hot = 1.0h - smoothstep(_HotRange * 0.5h, _HotRange, keyDistance);

                float3 p = input.pivotOffset * _FlameScale;
                p.y -= _Time.y * _FlameSpeed * _FlameScale;
                float turbulence = Noise(p * 0.9 + 11.0);
                float flame = Noise(float3(p.x + turbulence, p.y * 0.55, p.z + turbulence)) * 0.65 + Noise(p * float3(2.3, 1.2, 2.3)) * 0.35;
                half cut = 1.0h - _FlameAmount * _Rage;
                half lick = smoothstep(cut, cut + 0.1h, flame + 0.2h);

                half3 normal = normalize(input.normalWS);
                half3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                half rim = pow(1.0h - saturate(dot(normal, view)), _RimPower);

                half3 color = albedo * _HotColor.rgb * hot * pulse
                            + _FlameColor.rgb * lick * saturate(0.12h + rim * 1.6h)
                            + _RimColor.rgb * rim * pulse * 0.8h;
                // Phần nóng giữ nguyên màu gốc, phần còn lại sạm đi. Mức giận nhẹ thì gần như không sạm.
                half char = _Char * _Rage * _Rage * (1.0h - hot);
                return half4(color * _Rage, char);
            }
            ENDHLSL
        }
    }
}
