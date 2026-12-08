// The one shader behind every AxCanvasItem (Phase 5b slice 8): Sprites/Default's look, an optional point-sampling
// variant for the original's TEXTURE_FILTER_NEAREST sites, and the original's 2D point-light maths.
//
// Look: vertex colour x _Color x _RendererColor (the node's modulate) x texture, straight alpha blended as the original's
// BLEND_MODE_MIX, no culling, no depth. The output is converted to 8 bits first, as the original's GPU does (AxBlend.cginc).
//
// Point sampling (keyword _NEAREST): the texel that contains each UV is read with Texture2D.Load. A snapped tex2D still
// blended rows vertically (measured in p5_draw_sprites), Load matches the original.
//
// Lights: for each light in the global list, the original's canvas.glsl does, per pixel of a lit item,
//   uv    = lightMatrix * position            (0..1 across the light texture; outside it the light adds nothing)
//   light = texture(lightTexture, uv)
//   light.rgb *= lightColor.rgb * (lightColor.a * energy) * baseColor.rgb
//   ADD: colour += light.rgb * light.a    SUB: colour -= ...    MIX: colour = mix(colour, light.rgb, light.a)
// where baseColor is the item's colour before lighting. The result is clamped to 0..1 before the alpha multiply, as a
// fixed-point render target does with the fragment output. The lights come from AxLight2D through shader globals:
//   _AxLightCount, _AxLightU[i] / _AxLightV[i] (x, y = matrix row, z = translation, w = texture layer, applied to
//   the item's world xy), _AxLightColor[i] (rgb = colour, a = colour alpha x energy), _AxLightMode[i] (0 add, 1 sub,
//   2 mix) and the Texture2DArray _AxLightTex.
// Needs shader target 4.5 (D3D11, Metal, Vulkan, GLES3.1+).
Shader "AxiomForce/AxCanvasLit"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [PerRendererData] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [PerRendererData] _AxLit ("Lit (0 outside canvas layer 0)", Float) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha   // The original's BLEND_MODE_MIX (straight alpha)

        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ _NEAREST
            #include "UnityCG.cginc"
            #include "AxBlend.cginc"

            #define AX_MAX_LIGHTS 16

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float2 pixelUv  : TEXCOORD1;   // The original's (u, v), V down from the top (mesh uv2)
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float2 world    : TEXCOORD1;
                float2 pixelUv  : TEXCOORD2;
            };

            fixed4 _Color;
            fixed4 _RendererColor;
            float _AxLit;   // 0 for items in a CanvasLayer other than 0: the original lights reach only layer 0
            Texture2D _MainTex;
            SamplerState sampler_MainTex;
            float4 _MainTex_TexelSize;

            float _AxLightCount;
            float4 _AxLightU[AX_MAX_LIGHTS];
            float4 _AxLightV[AX_MAX_LIGHTS];
            float4 _AxLightColor[AX_MAX_LIGHTS];
            float _AxLightMode[AX_MAX_LIGHTS];
            UNITY_DECLARE_TEX2DARRAY(_AxLightTex);

            // Bilinear filtering done by hand, in the original's row order (V down from the top), as the original's GPU filters it.
            // The hardware sampler quantises each weight to a fixed number of bits, and on Unity's flipped V the quantised
            // weight of a row is not the mirror of the original's, which shifted scaled Linear art by a fraction of a texel.
            // Texels are read with Load and the rows flipped here instead; edges clamp, as the original's canvas sampler does
            // without repeat. Measured against the original goldens (1920x1080, worst share of pixels that differ):
            //   weight rounded to 1/256:   sprites 0.038%, texrect 0.030%, textures 0.077%  (used)
            //   weight truncated to 1/256: sprites 0.17%,  texrect 0.48%,  textures 1.45%
            //   weight not quantised:      sprites 0.11%,  texrect 0.30%,  textures 0.61%
            //   hardware Sample (before):  sprites 0.63%,  texrect 0.85%,  textures 0.15%
            float4 AxBilinear(float2 guv)
            {
                int2 size = int2(_MainTex_TexelSize.z + 0.5, _MainTex_TexelSize.w + 0.5);
                float2 g = guv * float2(size) - 0.5;
                float2 i0 = floor(g);
                float2 w = round((g - i0) * 256.0) / 256.0;
                int2 a = clamp(int2(i0), int2(0, 0), size - 1);
                int2 b = clamp(int2(i0) + 1, int2(0, 0), size - 1);
                // The original row r is Unity row size.y - 1 - r.
                int ra = size.y - 1 - a.y, rb = size.y - 1 - b.y;
                float4 t00 = _MainTex.Load(int3(a.x, ra, 0)), t10 = _MainTex.Load(int3(b.x, ra, 0));
                float4 t01 = _MainTex.Load(int3(a.x, rb, 0)), t11 = _MainTex.Load(int3(b.x, rb, 0));
                return lerp(lerp(t00, t10, w.x), lerp(t01, t11, w.x), w.y);
            }

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.texcoord = IN.texcoord;
                OUT.pixelUv = IN.pixelUv;
                OUT.color = IN.color * _Color * _RendererColor;
                OUT.world = mul(unity_ObjectToWorld, IN.vertex).xy;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
            #ifdef _NEAREST
                int2 size = int2(_MainTex_TexelSize.z + 0.5, _MainTex_TexelSize.w + 0.5);
                // x: floor. y: ceil - 1, because Unity's V is flipped (1 - the original V). Both give the same texel except on an
                // exact texel boundary, where the original takes the texel below the boundary in its own top-down rows; floor on
                // the flipped V would take the one above (measured: the 1.5x Nearest sprite in p5_draw_sprites, 565 px).
                float2 st = IN.texcoord * float2(size);
                int2 texel = clamp(int2(floor(st.x), ceil(st.y) - 1), int2(0, 0), size - 1);
                float4 c = _MainTex.Load(int3(texel, 0)) * IN.color;
            #else
                float4 c = AxBilinear(IN.pixelUv) * IN.color;
            #endif

                float3 baseRgb = c.rgb;
                int count = _AxLit > 0.5 ? (int)_AxLightCount : 0;
                for (int i = 0; i < count; i++)
                {
                    float2 uv = float2(dot(_AxLightU[i].xy, IN.world) + _AxLightU[i].z,
                                       dot(_AxLightV[i].xy, IN.world) + _AxLightV[i].z);
                    // Outside the light texture the light adds nothing.
                    if (any(uv < 0.0) || any(uv >= 1.0)) continue;
                    float4 l = UNITY_SAMPLE_TEX2DARRAY_LOD(_AxLightTex, float3(uv, _AxLightU[i].w), 0);
                    l.rgb *= _AxLightColor[i].rgb * _AxLightColor[i].a;
                    l.rgb *= baseRgb;
                    int mode = (int)_AxLightMode[i];
                    if (mode == 0) c.rgb += l.rgb * l.a;
                    else if (mode == 1) c.rgb -= l.rgb * l.a;
                    else c.rgb = lerp(c.rgb, l.rgb, l.a);
                }

                // Clamped and rounded to 8 bits before the blend, as the original's Vulkan target does (AxBlend.cginc).
                return AxFixedPointOutput(c);
            }
            ENDCG
        }
    }
}
