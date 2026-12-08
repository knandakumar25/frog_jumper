// What the original's renderer does with a canvas fragment before blending it into an 8-bit target, for the shaders that draw
// The original canvas items (AxCanvasLit, CyberDialogueBubble, CyberScanlines).
//
// The original records on Vulkan. On this machine's GPU the colour and alpha a fragment writes are converted to 8 bits before
// the fixed-function blend: each channel is first cut to 16 fraction bits (truncated), then rounded half up to a whole
// 1/255 step. The blend (SrcAlpha, OneMinusSrcAlpha) then runs exactly on those 8-bit values and the result is rounded.
// Unity on D3D11 converts with a different rounding (0.9 becomes 230, not 229), so the shader converts first.
//
// Measured, not guessed:
//   - p5_alpha_probe draws white over black at every half-way alpha (k + 0.5) / 255, nudged by +-1e-7 to +-1e-4. The
//     16-bit-truncate-then-round rule matches all 2,295 cells; plain rounding of the float misses 1,077, float32
//     round-half-even 1,153, and truncation to 18 or more bits 26 or more.
//   - Blending those 8-bit values exactly matches all 315 blend cells of p5_alpha_probe and p5_color_probe; blending
//     16-bit values misses 51.
// Ties cannot occur in the blend result (s*a + d*(255 - a) is never an odd multiple of 255/2), so D3D11's rounding of the
// blended value agrees with the original's.
//
// Every step below is exact in float32: c * 65536 is a power-of-two scale, floor(x) / 65536 has at most 16 fraction
// bits, and m * 255 < 2^24 for m < 65536.
#ifndef AX_BLEND_INCLUDED
#define AX_BLEND_INCLUDED

/// The 8-bit value the GPU blends with for each channel of a fragment output in 0..1 (as a 0..1 float).
inline float4 AxTo8Bit(float4 c)
{
    float4 t = floor(saturate(c) * 65536.0) / 65536.0;
    return floor(t * 255.0 + 0.5) / 255.0;
}

/// Clamps and converts the output as the original's GPU does before blending. The shaders blend straight alpha with the original's
/// own factors ("Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha"), so every value the blender sees is an exact
/// 1/255 step and D3D11's own conversion cannot change it. A premultiplied output would not be: colour x alpha falls
/// between steps and D3D11 rounds it (measured: 62 of 255 blend cells one level off in p5_alpha_probe).
inline float4 AxFixedPointOutput(float4 c)
{
    return AxTo8Bit(c);
}

#endif
