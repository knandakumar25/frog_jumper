Shader "Hidden/AxiomForce/FrontEndGlow"
{
    Properties
    {
        _MainTex ("Source", 2D) = "black" {}
        _BlendTex ("Glow level", 2D) = "black" {}
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        CGINCLUDE
        #include "UnityCG.cginc"

        sampler2D _MainTex;
        float4 _MainTex_TexelSize;
        sampler2D _BlendTex;
        float2 _GlowWeights;

        // The authored settings come from assets/themes/cyber_glow.frames. The remaining
        // constants are the original's Mobile defaults and its blur_raster/tonemap_mobile kernels.
        static const float Exposure = 1.08;
        static const float Strength = 1.05;
        static const float Intensity = 1.15;
        static const float Bloom = 0.24;
        static const float Threshold = 0.8;
        static const float ThresholdWidth = 2.0;
        static const float LuminanceCap = 12.0;
        static const float Brightness = 1.03;
        static const float Contrast = 1.08;
        static const float Saturation = 1.14;

        float3 SampleBlock(float2 uv, float2 offset)
        {
            float3 color = tex2D(_MainTex, uv - offset).rgb;
            color += tex2D(_MainTex, uv + float2(offset.x, -offset.y)).rgb;
            color += tex2D(_MainTex, uv + float2(-offset.x, offset.y)).rgb;
            color += tex2D(_MainTex, uv + offset).rgb;
            return color * 0.25;
        }

        float3 ToLinear(float3 color)
        {
            #if defined(UNITY_COLORSPACE_GAMMA)
                return float3(GammaToLinearSpaceExact(color.r), GammaToLinearSpaceExact(color.g),
                    GammaToLinearSpaceExact(color.b));
            #else
                return color;
            #endif
        }

        float4 Gather(v2f_img input) : SV_Target
        {
            float2 texel = abs(_MainTex_TexelSize.xy);
            float3 color = ToLinear(SampleBlock(input.uv, texel)) * (Exposure * Strength * Strength);
            float peak = max(color.r, max(color.g, color.b));
            float feedback = max(smoothstep(Threshold, Threshold + ThresholdWidth, peak), Bloom);
            return float4(min(color * feedback, LuminanceCap), 1);
        }

        float4 Downsample(v2f_img input) : SV_Target
        {
            return float4(SampleBlock(input.uv, abs(_MainTex_TexelSize.xy) * 0.75) * Strength, 1);
        }

        float4 Upsample(v2f_img input) : SV_Target
        {
            float2 texel = abs(_MainTex_TexelSize.xy);
            float2 destinationPixel = floor(input.uv / texel * 2.0);
            float2 position = destinationPixel * 0.5 + 0.5;
            float2 fraction = frac(position);
            float2 center = floor(position) * texel;
            float2 edge = float2(-1.5 + 25.0 / 32.0, 0.5 + 3.0 / 64.0);
            float2 x = lerp(edge, -edge.yx, fraction.x * 2.0) * texel.x;
            float2 y = lerp(edge, -edge.yx, fraction.y * 2.0) * texel.y;
            float2 weight = abs(fraction * 2.0 - 0.357386);
            float3 nearRow = lerp(tex2D(_MainTex, center + float2(x.x, y.x)).rgb,
                tex2D(_MainTex, center + float2(x.y, y.x)).rgb, weight.x);
            float3 farRow = lerp(tex2D(_MainTex, center + float2(x.x, y.y)).rgb,
                tex2D(_MainTex, center + float2(x.y, y.y)).rgb, weight.x);
            float3 glow = lerp(nearRow, farRow, weight.y) * _GlowWeights.x;
            return float4(glow + tex2D(_BlendTex, input.uv).rgb * _GlowWeights.y, 1);
        }

        float3 AcesCurve(float3 value)
        {
            return (value * (value + 0.0245786) - 0.000090537) /
                (value * (0.983729 * value + 0.432951) + 0.238081);
        }

        // ACES fit by Stephen Hill, from TheRealMJP/BakingLab (MIT), as used by the original Mobile.
        float3 Aces(float3 color)
        {
            const float3x3 toReference = float3x3(
                0.59719, 0.35458, 0.04823,
                0.07600, 0.90834, 0.01566,
                0.02840, 0.13383, 0.83777);
            const float3x3 toOutput = float3x3(
                1.60475, -0.53108, -0.07367,
                -0.10208, 1.10813, -0.00605,
                -0.00327, -0.07276, 1.07602);
            const float bias = 1.8;
            return mul(toOutput, AcesCurve(mul(toReference, color * bias))) / AcesCurve(float3(bias, bias, bias));
        }

        float4 Composite(v2f_img input) : SV_Target
        {
            float4 source = tex2D(_MainTex, input.uv);
            float3 exposed = ToLinear(source.rgb) * Exposure + tex2D(_BlendTex, input.uv).rgb * Intensity;
            float3 color = max(0, Aces(exposed) * Brightness);
            color = float3(LinearToGammaSpaceExact(color.r), LinearToGammaSpaceExact(color.g),
                LinearToGammaSpaceExact(color.b));
            color = lerp(0.5, color, Contrast);
            color = lerp(dot(color, float3(1.0 / 3.0, 1.0 / 3.0, 1.0 / 3.0)), color, Saturation);
            #if !defined(UNITY_COLORSPACE_GAMMA)
                color = float3(GammaToLinearSpaceExact(color.r), GammaToLinearSpaceExact(color.g),
                    GammaToLinearSpaceExact(color.b));
            #endif
            return float4(saturate(color), source.a);
        }
        ENDCG

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Gather
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Downsample
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Upsample
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Composite
            ENDCG
        }
    }
}
