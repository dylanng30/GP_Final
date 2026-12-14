// Vertical (height) fog for URP - full-screen pass.
// Used by a Full Screen Pass Renderer Feature (requirements: Depth). All values are global shader
// properties pushed by VerticalFogController, so the fog only shows in scenes that contain an enabled controller.
Shader "Game/Fog/VerticalFog"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "VerticalFog"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float  _VFog_Enabled;
            float4 _VFog_Color;        // rgb: fog colour (bottom), a: unused
            float4 _VFog_TopColor;     // rgb: colour toward the top of the fog layer
            float4 _VFog_Height;       // x: base height, y: falloff, z: density, w: colour gradient height
            float4 _VFog_Distance;     // x: start distance, y: sky distance, z: sky fog amount, w: max opacity
            float4 _VFog_SunDir;       // xyz: direction toward the sun, w: scatter exponent
            float4 _VFog_SunColor;     // rgb: sun colour * intensity
            float4 _VFog_Noise;        // x: scale, y: strength, zw: wind (world units / second)

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash(i);
                float b = Hash(i + float2(1, 0));
                float c = Hash(i + float2(0, 1));
                float d = Hash(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float FogNoise(float2 p)
            {
                return ValueNoise(p) * 0.65 + ValueNoise(p * 2.3 + 17.1) * 0.35;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                if (_VFog_Enabled < 0.5) return 0;

                float2 uv = input.texcoord;
                float rawDepth = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                float depth = rawDepth;
                bool isSky = rawDepth <= 1e-6;
            #else
                float depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, rawDepth);
                bool isSky = rawDepth >= 1.0 - 1e-6;
            #endif

                float3 worldPos = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 camPos = _WorldSpaceCameraPos;
                float3 ray = worldPos - camPos;
                float dist = length(ray);
                float3 dir = ray / max(dist, 1e-4);
                if (isSky) dist = _VFog_Distance.y;

                float baseHeight = _VFog_Height.x;
                float falloff    = max(_VFog_Height.y, 1e-4);
                float density    = _VFog_Height.z;

                // Exponential height fog, integrated along the view ray (from start distance to the pixel).
                float startDist = min(_VFog_Distance.x, dist);
                float d   = dist - startDist;
                float h0  = camPos.y + dir.y * startDist - baseHeight;
                float kdy = falloff * dir.y * d;
                float shape = abs(kdy) > 0.01 ? (1.0 - exp(-kdy)) / kdy : 1.0 - 0.5 * kdy;
                float optical = density * d * exp(clamp(-falloff * h0, -80.0, 20.0)) * shape;

                // Drifting density variation, sampled half-way along the fogged part of the ray.
                float3 midPos = camPos + dir * (startDist + d * 0.5);
                float n = FogNoise(midPos.xz * _VFog_Noise.x + _VFog_Noise.zw * _VFog_Noise.x * _Time.y);
                optical *= max(0.0, 1.0 + (n - 0.5) * 2.0 * _VFog_Noise.y);

                float fog = 1.0 - exp(-optical);
                if (isSky) fog *= _VFog_Distance.z;
                fog = min(fog, _VFog_Distance.w);

                // Colour: bottom -> top gradient by height of the shaded point, plus forward sun scattering.
                float pointHeight = (isSky ? camPos.y + dir.y * dist : worldPos.y) - baseHeight;
                float g = saturate(pointHeight / max(_VFog_Height.w, 1e-3));
                float3 col = lerp(_VFog_Color.rgb, _VFog_TopColor.rgb, g);
                float sun = pow(saturate(dot(dir, _VFog_SunDir.xyz)), _VFog_SunDir.w);
                col += _VFog_SunColor.rgb * sun;

                return half4(col, fog);
            }
            ENDHLSL
        }
    }
}
