// Shader nhẹ cho nhà và nền lát dùng texture bảng màu: khuếch tán đơn giản thay cho URP/Lit.
// Màu đỉnh kênh R là bóng tối đã bake (mesh không có màu đỉnh thì mặc định là trắng, tức không tối).
// Bật Ground Shade thì đọc thêm bóng tĩnh từ kênh A của mask đất, dùng cho nền lát nằm sát mặt đất.
Shader "Game/Environment/PaletteLit"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _OcclusionStrength ("Baked Occlusion", Range(0, 1)) = 0.8
        [Toggle(_GROUND_SHADE)] _GroundShade ("Ground Shade", Float) = 0
        [NoScaleOffset] _RoadMask ("Ground Mask (A shade)", 2D) = "white" {}
        _MaskRect ("Mask Rect (min x, min z, 1/size x, 1/size z)", Vector) = (0, 0, 1, 1)
        _ShadeAmbient ("Shade On Ambient", Range(0, 1)) = 0.3
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _MaskRect;
            half4 _BaseColor;
            half _OcclusionStrength;
            half _GroundShade;
            half _ShadeAmbient;
            half _Cull;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _GROUND_SHADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);  SAMPLER(sampler_BaseMap);
            TEXTURE2D(_RoadMask); SAMPLER(sampler_RoadMask);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4 color       : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 positionWS   : TEXCOORD0;
                half4 normalFog     : TEXCOORD1;
                float3 uvOcclusion  : TEXCOORD2;
                half3 vertexLight   : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                half3 normal = TransformObjectToWorldNormal(input.normalOS);
                output.normalFog = half4(normal, ComputeFogFactor(output.positionCS.z));
                output.uvOcclusion = float3(TRANSFORM_TEX(input.uv, _BaseMap), lerp(1.0h, input.color.r, _OcclusionStrength));
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    output.vertexLight = VertexLighting(output.positionWS, normal);
                #else
                    output.vertexLight = 0;
                #endif
                return output;
            }

            half4 Frag(Varyings input, bool isFront : SV_IsFrontFace) : SV_Target
            {
                half3 normal = normalize(input.normalFog.xyz) * (isFront ? 1.0h : -1.0h);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvOcclusion.xy).rgb * _BaseColor.rgb;
                half occlusion = input.uvOcclusion.z;

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half shadow = mainLight.shadowAttenuation;
                #if defined(_GROUND_SHADE)
                    half shade = SAMPLE_TEXTURE2D(_RoadMask, sampler_RoadMask, (input.positionWS.xz - _MaskRect.xy) * _MaskRect.zw).a;
                    shadow = min(shadow, shade);
                    occlusion *= lerp(1.0h, shade, _ShadeAmbient);
                #endif

                half3 lighting = SampleSH(normal) * occlusion + input.vertexLight
                    + mainLight.color * (saturate(dot(normal, mainLight.direction)) * shadow * mainLight.distanceAttenuation);

                #if defined(_ADDITIONAL_LIGHTS)
                    uint lightCount = GetAdditionalLightsCount();
                    for (uint i = 0u; i < lightCount; i++)
                    {
                        Light light = GetAdditionalLight(i, input.positionWS);
                        lighting += light.color * (saturate(dot(normal, light.direction)) * light.distanceAttenuation);
                    }
                #endif

                return half4(MixFog(albedo * lighting, input.normalFog.w), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 position = TransformObjectToWorld(input.positionOS.xyz);
                float3 normal = TransformObjectToWorldNormal(input.normalOS);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(position, normal, _LightDirection)));
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        // Pass sương toàn màn hình đọc depth, nên phải có mặt trong depth prepass.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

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
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS    : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input, bool isFront : SV_IsFrontFace) : SV_Target
            {
                return half4(normalize(input.normalWS) * (isFront ? 1.0h : -1.0h), 0.0h);
            }
            ENDHLSL
        }
    }
}
