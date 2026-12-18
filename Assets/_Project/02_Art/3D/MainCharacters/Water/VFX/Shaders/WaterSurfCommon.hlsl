// Phần dùng chung của bộ shader lướt sóng Mermaid.
// Các biến _Presence/_Intensity/_Phase/_Bend do MermaidWaterSurfVFX đẩy vào qua MaterialPropertyBlock.
#ifndef WATER_SURF_COMMON_INCLUDED
#define WATER_SURF_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D(_NoiseTex);
SAMPLER(sampler_NoiseTex);

float Hash11(float n)
{
    return frac(sin(n * 127.1) * 43758.5453);
}

/// Ngọn nước mềm: sườn trước thoải dài, đỉnh bo nhẹ, sườn sau đổ nhanh. Không dùng răng cưa nhọn để tránh cảm giác băng.
float WaterFinger(float x, float seed)
{
    float cell = floor(x);
    float f = x - cell;
    float t = f < 0.70 ? f / 0.70 : (1.0 - f) / 0.30;
    float rise = t * t * (2.7 - 1.7 * t);
    return rise * (0.25 + 0.75 * Hash11(cell + seed));
}

/// Chuyển động chung cho sóng và dải nước để hai lớp luôn khít nhau.
float3 DeformWater(float3 p, float u, float s, float phase, float bend, float presence, float intensity)
{
    float tail = smoothstep(0.15, 1.0, u);
    // Sóng dâng lên khi bắt đầu lướt, cao thêm khi tăng tốc, hạ xuống khi dừng.
    p.y *= lerp(0.30, 1.0, smoothstep(0.0, 1.0, presence)) * lerp(0.86, 1.0, saturate(intensity)) * (1.0 + 0.16 * saturate(intensity - 1.0));
    p.y += sin(s * 3.1 - phase * 2.2) * 0.035 * smoothstep(0.05, 0.4, u);
    p.x += sin(s * 2.3 - phase * 1.7 + 1.3) * 0.045 * tail;
    p.x += bend * tail * tail;
    return p;
}

#endif
