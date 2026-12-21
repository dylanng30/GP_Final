// Sóng nước chính: mặt nước trong, mép bọt trắng lởm chởm kiểu vẽ tay, vân chảy về phía sau.
// Dữ liệu mesh: uv0 = (dọc sóng 0-1, ngang -1..1), uv1 = (mét dọc sóng, mét từ tâm tới mép), uv2 = (seed, lớp 0 chính / 1 đế / 2 lõi).
Shader "Game/VFX/WaterSurfWave"
{
    Properties
    {
        [HDR] _DeepColor ("Deep", Color) = (0.004, 0.085, 0.62, 1)
        [HDR] _MidColor ("Mid", Color) = (0.008, 0.24, 0.90, 1)
        [HDR] _ShallowColor ("Shallow (Cyan)", Color) = (0.02, 0.64, 0.76, 1)
        [HDR] _FoamColor ("Foam Edge", Color) = (0.62, 0.90, 1, 1)
        _Opacity ("Body Opacity", Range(0, 1)) = 0.62
        _Glow ("Glow", Range(0, 4)) = 1

        [Header(Edge)]
        _FoamWidth ("Foam Width (m)", Range(0, 0.2)) = 0.026
        _EdgeFrequency ("Crests Per Meter", Range(0.2, 6)) = 1.55
        _EdgeAmount ("Crest Amount", Range(0, 0.8)) = 0.50
        _EdgeLean ("Crest Lean (m)", Range(0, 1.5)) = 0.5

        [Header(Surface)]
        _NoiseTex ("Noise (RG flow, B ridge)", 2D) = "gray" {}
        _NoiseScale ("Noise Scale", Float) = 0.55
        _Distortion ("UV Distortion", Range(0, 0.4)) = 0.12
        _Streak ("Flow Lines", Range(0, 1)) = 0.45
        _FresnelPower ("Fresnel Power", Range(0.5, 8)) = 2.6
        _Fresnel ("Fresnel Strength", Range(0, 2)) = 0.55

        [HideInInspector] _Presence ("Presence", Range(0, 1)) = 1
        [HideInInspector] _Intensity ("Intensity", Float) = 1
        [HideInInspector] _Phase ("Flow Phase (m)", Float) = 0
        [HideInInspector] _Bend ("Turn Bend (m)", Float) = 0
        [HideInInspector] _GlowScale ("Glow Scale", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        // Premultiplied: thân nước che nền vừa phải, phần phát sáng cộng thêm lên trên.
        Blend One OneMinusSrcAlpha
        ZWrite Off

        HLSLINCLUDE
        #include "WaterSurfCommon.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _DeepColor;
            half4 _MidColor;
            half4 _ShallowColor;
            half4 _FoamColor;
            float4 _NoiseTex_ST;
            half _Opacity;
            half _Glow;
            float _FoamWidth;
            float _EdgeFrequency;
            float _EdgeAmount;
            float _EdgeLean;
            float _NoiseScale;
            float _Distortion;
            half _Streak;
            half _FresnelPower;
            half _Fresnel;
            float _Presence;
            float _Intensity;
            float _Phase;
            float _Bend;
            float _GlowScale;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            float2 metric : TEXCOORD1;
            float2 layer : TEXCOORD2;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float4 uv : TEXCOORD0; // u, v, mét dọc, mét ngang
            float3 normalWS : TEXCOORD1;
            float3 viewWS : TEXCOORD2;
            float2 layer : TEXCOORD3;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            float3 p = DeformWater(input.positionOS.xyz, input.uv.x, input.metric.x, _Phase, _Bend, _Presence, _Intensity);
            float3 positionWS = TransformObjectToWorld(p);
            output.positionCS = TransformWorldToHClip(positionWS);
            output.uv = float4(input.uv, input.metric);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.viewWS = GetWorldSpaceViewDir(positionWS);
            output.layer = input.layer;
            return output;
        }

        half4 Shade(Varyings input, half side)
        {
            float u = input.uv.x;
            float v = input.uv.y;
            float s = input.uv.z;
            float halfWidth = input.uv.w;
            float edge = abs(v);
            float across = v * halfWidth;
            // round: seed bị nội suy lệch rất nhỏ cũng làm hash nhảy loạn, gây nhiễu hạt ở mép.
            float seed = round(input.layer.x) + (v < 0.0 ? 37.0 : 0.0);
            half isBase = saturate(1.0 - abs(input.layer.y - 1.0));
            half isCore = saturate(input.layer.y - 1.0);

            // Vân nước trôi về phía sau, bị chính nó bẻ cong.
            float2 flowUV = float2(s - _Phase, across) * _NoiseScale + input.layer.x * 0.173;
            half2 warp = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, flowUV * 0.55 + float2(-_Phase * 0.06, _Phase * 0.09)).rg - 0.5;
            half3 noise = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, flowUV * float2(0.62, 1.25) + warp * _Distortion * 2.0).rgb;

            // Viền sóng: ngọn lớn + ngọn nhỏ, trôi chậm hơn vân để dễ đọc hình.
            float x = s - _EdgeLean * edge * edge - _Phase * 0.62;
            float crest = WaterFinger(x * _EdgeFrequency, seed) + 0.16 * WaterFinger(x * _EdgeFrequency * 2.3 + 0.4, seed + 11.0);
            float amount = _EdgeAmount * (1.0 - 0.45 * isBase);
            float limit = 0.97 - amount + amount * crest + warp.x * 0.14;
            limit = min(limit, 0.985);
            // Mọc dần từ mũi sóng ra sau; khi tắt thì rút mỏng lại thay vì mờ đều.
            limit *= saturate((_Presence * 1.25 - u) * 5.0) * lerp(0.45, 1.0, _Presence);

            float distanceToEdge = (limit - edge) * halfWidth;
            float aa = max(fwidth(distanceToEdge), 1e-4);
            // Phần đã rút hết phải biến mất hẳn, không để lại sợi viền ở giữa lòng sóng.
            half mask = saturate(distanceToEdge / aa + 0.5) * smoothstep(0.01, 0.10, limit);
            clip(mask - 0.004);

            half3 normal = normalize(input.normalWS) * side;
            half3 view = normalize(input.viewWS);
            half facing = saturate(abs(dot(normal, view)));
            half fresnel = pow(1.0 - facing, _FresnelPower) * _Fresnel;

            // Thân nước: lòng xanh đậm, lên mép và về mũi sóng thì chuyển cyan.
            half depth = saturate(edge / max(limit, 0.05));
            half tone = saturate(depth * 0.40 + (noise.r - 0.5) * 1.5 + 0.26 * smoothstep(0.45, 0.0, u) + 0.16);
            half3 body = lerp(_DeepColor.rgb, _MidColor.rgb, smoothstep(0.12, 0.48, tone));
            body = lerp(body, _ShallowColor.rgb, smoothstep(0.50, 0.92, tone));
            body = lerp(body, _ShallowColor.rgb, isCore * 0.22);

            // Dải sáng mềm và sợi nước mảnh chạy dọc dòng chảy.
            half streak = smoothstep(0.60, 0.86, noise.b) * _Streak;
            half band = smoothstep(0.54, 0.62, noise.g) * 0.10;

            // Bọt mép dày mỏng không đều + một đường phụ phía trong.
            // Ngọn sóng đội bọt trắng dày, chân sóng chỉ còn viền mảnh.
            float foamWidth = _FoamWidth * (0.35 + 0.8 * noise.g + 2.0 * crest * crest) * (1.0 + 0.5 * saturate(_Intensity - 1.0)) * (1.0 - 0.35 * isBase);
            half foam = 1.0 - smoothstep(foamWidth * 0.55, foamWidth, distanceToEdge);
            half halo = exp(-max(distanceToEdge, 0.0) / (_FoamWidth * 2.6));
            float inner = abs(distanceToEdge - _FoamWidth * (2.6 + 2.2 * noise.r));
            half innerLine = (1.0 - smoothstep(0.0, _FoamWidth * 0.30, inner)) * smoothstep(0.42, 0.62, noise.r) * 0.55;
            foam = saturate(foam + innerLine);

            half light = saturate(streak * 0.42 + band + fresnel * 0.28 + halo * 0.12);
            half3 color = lerp(body, lerp(_ShallowColor.rgb, _FoamColor.rgb, 0.55), light);
            half alpha = saturate(_Opacity * lerp(1.0, 0.72, isBase) * (0.62 + 0.38 * noise.r + 0.2 * (1.0 - depth)) + light * 0.45);

            color = lerp(color, _FoamColor.rgb, foam);
            alpha = lerp(alpha, 0.97, foam);

            half glow = _Glow * _GlowScale;
            half3 emission = (_FoamColor.rgb * foam * 0.30 + _ShallowColor.rgb * (halo * 0.16 + streak * 0.12 + fresnel * 0.08)) * glow;

            half fade = mask * smoothstep(0.0, 0.35, _Presence) * smoothstep(1.0, 0.95, u);
            return half4((color * alpha + emission) * fade, alpha * fade);
        }
        ENDHLSL

        // Vẽ mặt sau trước để lòng sóng nhìn xuyên đúng thứ tự.
        Pass
        {
            Name "WaterBack"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target { return Shade(input, -1.0); }
            ENDHLSL
        }

        Pass
        {
            Name "WaterFront"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target { return Shade(input, 1.0); }
            ENDHLSL
        }
    }
}
