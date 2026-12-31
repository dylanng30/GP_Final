// Mặt đất đảo làng: màu nền theo đỉnh, chi tiết cỏ/đất/đá gộp trong một texture, đường đi lấy từ mask nên viền mềm.
// Chỉ 4 lần đọc texture (chi tiết, đá, loang màu, mask) để chạy được trên mobile.
Shader "Game/Environment/GroundBlend"
{
    Properties
    {
        [NoScaleOffset] _DetailMap ("Detail (R grass, G dirt, B rock)", 2D) = "gray" {}
        [NoScaleOffset] _RoadMask ("Mask (R road, G rock, B grass, A shade)", 2D) = "black" {}
        _MaskRect ("Mask Rect (min x, min z, 1/size x, 1/size z)", Vector) = (0, 0, 1, 1)
        _DetailScale ("Detail Size (m)", Float) = 6
        _MacroScale ("Color Patch Size (m)", Float) = 41
        _GrassStrength ("Grass Detail", Range(0, 2)) = 0.42
        _DirtStrength ("Dirt Detail", Range(0, 2)) = 0.2
        _RockStrength ("Rock Detail", Range(0, 2)) = 0.7
        _MacroStrength ("Color Patches", Range(0, 1)) = 0.22
        _RoadColor ("Road Color", Color) = (0.78, 0.58, 0.33, 1)
        _RoadEdgeColor ("Road Edge Color", Color) = (0.52, 0.45, 0.22, 1)
        _ShadeAmbient ("Shade On Ambient", Range(0, 1)) = 0.3
        _RockColor ("Painted Rock Color", Color) = (0.42, 0.37, 0.33, 1)
        _GrassColor ("Painted Grass Color", Color) = (0.34, 0.69, 0.23, 1)
        [Toggle(_WILDS)] _Wilds ("Wilds (mask G scorch, B dark road)", Float) = 0
        _RoadDarkColor ("Wilds Road Color", Color) = (0.5, 0.33, 0.2, 1)
        _RoadDarkEdgeColor ("Wilds Road Edge Color", Color) = (0.3, 0.21, 0.18, 1)
        _ScorchColor ("Scorched Ground Color", Color) = (0.15, 0.1, 0.09, 1)
        _RoadEdgeSoftness ("Road Edge Softness", Range(0.02, 0.5)) = 0.26
        _RoadEdgeNoise ("Road Edge Noise", Range(0, 1)) = 0.45
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _MaskRect;
            half4 _RoadColor;
            half4 _RoadEdgeColor;
            half4 _RockColor;
            half4 _GrassColor;
            half4 _RoadDarkColor;
            half4 _RoadDarkEdgeColor;
            half4 _ScorchColor;
            float _DetailScale;
            float _MacroScale;
            half _GrassStrength;
            half _DirtStrength;
            half _RockStrength;
            half _MacroStrength;
            half _RoadEdgeSoftness;
            half _RoadEdgeNoise;
            half _ShadeAmbient;
            half _Wilds;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma shader_feature_local_fragment _WILDS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);
            TEXTURE2D(_RoadMask);  SAMPLER(sampler_RoadMask);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4 color       : COLOR;   // rgb: màu nền (sRGB), a: 1 = cỏ, 0 = đá/đất
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half4 normalFog   : TEXCOORD1;
                half4 color       : TEXCOORD2;
                half3 ambient     : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                half3 normal = TransformObjectToWorldNormal(input.normalOS);
                output.normalFog = half4(normal, ComputeFogFactor(output.positionCS.z));
                output.color = half4(SRGBToLinear(input.color.rgb), input.color.a);
                output.ambient = SampleSH(normal);
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    output.ambient += VertexLighting(output.positionWS, normal);
                #endif
                return output;
            }

            // Vân đất và cỏ làm mép lởm chởm tự nhiên, chỉ tác động ở vùng chuyển tiếp.
            half3 SharpenMask(half3 mask, half noise)
            {
                half3 edge = mask * (1.0h - mask) * 4.0h;
                return smoothstep(0.5h - _RoadEdgeSoftness, 0.5h + _RoadEdgeSoftness, mask + noise * _RoadEdgeNoise * edge);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 position = input.positionWS;
                half3 normal = normalize(input.normalFog.xyz);
                half3 detail = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, position.xz / _DetailScale).rgb - 0.5h;
                half macro = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, position.zx / _MacroScale).b - 0.5h;
                // Vách dốc chiếu theo chiều cao, theo trục mà vách quay mặt về, để vân đá không bị kéo dài.
                float side = abs(normal.x) > abs(normal.z) ? position.z : position.x;
                float2 cliffUV = float2(side, position.y) / _DetailScale;
                half cliff = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, cliffUV).b - 0.5h;
                half rock = lerp(cliff, detail.b, smoothstep(0.65h, 0.85h, normal.y));

                float2 maskUV = (position.xz - _MaskRect.xy) * _MaskRect.zw;
                half4 rawMask = SAMPLE_TEXTURE2D(_RoadMask, sampler_RoadMask, maskUV);
                half3 mask = SharpenMask(rawMask.rgb, detail.g - detail.r);

                half3 roadMain = _RoadColor.rgb;
                half3 roadEdge = _RoadEdgeColor.rgb;
                half grassWeight = input.color.a;
                half rockStrength = _RockStrength;
                #if defined(_WILDS)
                    // Đường và đất cháy chỉ nằm trên mặt đi được, không chảy xuống vách. Mặt phẳng ít vân đá hơn vách.
                    half flatness = smoothstep(0.45h, 0.75h, normal.y);
                    mask.r *= flatness;
                    mask.g = smoothstep(0.3h, 0.7h, rawMask.g + detail.b * 0.35h * rawMask.g * (1.0h - rawMask.g) * 4.0h) * flatness;
                    rockStrength *= lerp(1.0h, 0.45h, flatness);
                    // Vùng ngoài làng: G là đất cháy quanh dung nham, B là độ tối của đường khi vào đảo núi lửa.
                    half3 ground = lerp(input.color.rgb, _ScorchColor.rgb, mask.g * 0.85h);
                    grassWeight *= 1.0h - mask.g;
                    roadMain = lerp(roadMain, _RoadDarkColor.rgb, rawMask.b);
                    roadEdge = lerp(_RoadDarkEdgeColor.rgb, roadEdge, input.color.a);
                #else
                // Đá và cỏ vẽ tay chỉ đổi màu chỗ chưa phải đá hoặc cỏ, nên màu tự nhiên của mesh được giữ nguyên.
                half3 ground = lerp(input.color.rgb, _RockColor.rgb, mask.g * grassWeight);
                grassWeight *= 1.0h - mask.g;
                ground = lerp(ground, _GrassColor.rgb, mask.b * (1.0h - grassWeight));
                grassWeight = lerp(grassWeight, 1.0h, mask.b);
                #endif

                half surface = lerp(rock * rockStrength, detail.r * _GrassStrength, grassWeight);
                half3 albedo = ground * (1.0h + 2.0h * surface + macro * _MacroStrength * 2.0h);

                half3 roadColor = lerp(roadEdge, roadMain, smoothstep(0.45h, 0.95h, rawMask.r));
                roadColor *= 1.0h + 2.0h * detail.g * _DirtStrength + macro * _MacroStrength;
                albedo = saturate(lerp(albedo, roadColor, mask.r));

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(position));
                // Bóng tĩnh đã bake che cả nơi bóng thời gian thực không vẽ tới, bóng nhân vật vẫn là thời gian thực.
                half shadow = min(mainLight.shadowAttenuation, rawMask.a);
                half3 lighting = input.ambient * lerp(1.0h, rawMask.a, _ShadeAmbient)
                    + mainLight.color * (saturate(dot(normal, mainLight.direction)) * shadow * mainLight.distanceAttenuation);

                #if defined(_ADDITIONAL_LIGHTS)
                    uint lightCount = GetAdditionalLightsCount();
                    for (uint i = 0u; i < lightCount; i++)
                    {
                        Light light = GetAdditionalLight(i, position);
                        lighting += light.color * (saturate(dot(normal, light.direction)) * light.distanceAttenuation);
                    }
                #endif

                half3 color = MixFog(albedo * lighting, input.normalFog.w);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        // Pass sương toàn màn hình đọc depth, nên đất phải có mặt trong depth prepass.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS    : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target { return half4(normalize(input.normalWS), 0.0h); }
            ENDHLSL
        }
    }
}
