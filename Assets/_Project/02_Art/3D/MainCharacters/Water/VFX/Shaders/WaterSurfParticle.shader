// Giọt nước, bọt và bong bóng. Texture: R = sắc độ thân, G = viền và đốm sáng, A = hình dạng.
Shader "Game/VFX/WaterSurfParticle"
{
    Properties
    {
        [MainTexture] _BaseMap ("Mask (R tone, G highlight, A shape)", 2D) = "white" {}
        [HDR] _DeepColor ("Deep", Color) = (0.02, 0.20, 0.85, 1)
        [HDR] _ShallowColor ("Shallow", Color) = (0.06, 0.62, 0.95, 1)
        [HDR] _HighlightColor ("Highlight", Color) = (0.70, 0.93, 1, 1)
        _BodyOpacity ("Body Opacity", Range(0, 1)) = 0.6
        _Glow ("Glow", Range(0, 4)) = 1
        [HideInInspector] _GlowScale ("Glow Scale", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+2" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "Particle"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _HighlightColor;
                half _BodyOpacity;
                half _Glow;
                float _GlowScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 mask = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 color = lerp(_DeepColor.rgb, _ShallowColor.rgb, mask.r) * input.color.rgb;
                color = lerp(color, _HighlightColor.rgb, mask.g);
                half alpha = mask.a * input.color.a * lerp(_BodyOpacity, 1.0, mask.g);
                half3 emission = (_HighlightColor.rgb * mask.g * 0.35 + _ShallowColor.rgb * 0.08) * (_Glow * _GlowScale);
                return half4((color + emission) * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
