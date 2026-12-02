// The one shader behind every GodotCanvasItem (Phase 5b slice 8): Sprites/Default's look, an optional point-sampling
// variant for Godot's TEXTURE_FILTER_NEAREST sites, and Godot's 2D point-light maths.
//
// Look: vertex colour x _Color x _RendererColor (the node's modulate) x texture, premultiplied alpha, no culling, no depth.
//
// Point sampling (keyword _NEAREST): the texel that contains each UV is read with Texture2D.Load. A snapped tex2D still
// blended rows vertically (measured in p5_draw_sprites), Load matches Godot.
//
// Lights: for each light in the global list, Godot's canvas.glsl does, per pixel of a lit item,
//   uv    = lightMatrix * position            (0..1 across the light texture; outside it the light adds nothing)
//   light = texture(lightTexture, uv)
//   light.rgb *= lightColor.rgb * (lightColor.a * energy) * baseColor.rgb
//   ADD: colour += light.rgb * light.a    SUB: colour -= ...    MIX: colour = mix(colour, light.rgb, light.a)
// where baseColor is the item's colour before lighting. The result is clamped to 0..1 before the alpha multiply, as a
// fixed-point render target does with the fragment output. The lights come from GodotLight2D through shader globals:
//   _GodotLightCount, _GodotLightU[i] / _GodotLightV[i] (x, y = matrix row, z = translation, w = texture layer, applied to
//   the item's world xy), _GodotLightColor[i] (rgb = colour, a = colour alpha x energy), _GodotLightMode[i] (0 add, 1 sub,
//   2 mix) and the Texture2DArray _GodotLightTex.
// Needs shader target 4.5 (D3D11, Metal, Vulkan, GLES3.1+).
Shader "AxiomForce/GodotCanvasLit"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [PerRendererData] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [PerRendererData] _GodotLit ("Lit (0 outside canvas layer 0)", Float) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ _NEAREST
            #include "UnityCG.cginc"

            #define GODOT_MAX_LIGHTS 16

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float2 world    : TEXCOORD1;
            };

            fixed4 _Color;
            fixed4 _RendererColor;
            float _GodotLit;   // 0 for items in a CanvasLayer other than 0: Godot lights reach only layer 0
            Texture2D _MainTex;
            SamplerState sampler_MainTex;
            float4 _MainTex_TexelSize;

            float _GodotLightCount;
            float4 _GodotLightU[GODOT_MAX_LIGHTS];
            float4 _GodotLightV[GODOT_MAX_LIGHTS];
            float4 _GodotLightColor[GODOT_MAX_LIGHTS];
            float _GodotLightMode[GODOT_MAX_LIGHTS];
            UNITY_DECLARE_TEX2DARRAY(_GodotLightTex);

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color * _RendererColor;
                OUT.world = mul(unity_ObjectToWorld, IN.vertex).xy;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
            #ifdef _NEAREST
                int2 size = int2(_MainTex_TexelSize.z + 0.5, _MainTex_TexelSize.w + 0.5);
                int2 texel = clamp(int2(floor(IN.texcoord * float2(size))), int2(0, 0), size - 1);
                float4 c = _MainTex.Load(int3(texel, 0)) * IN.color;
            #else
                float4 c = _MainTex.Sample(sampler_MainTex, IN.texcoord) * IN.color;
            #endif

                float3 baseRgb = c.rgb;
                int count = _GodotLit > 0.5 ? (int)_GodotLightCount : 0;
                for (int i = 0; i < count; i++)
                {
                    float2 uv = float2(dot(_GodotLightU[i].xy, IN.world) + _GodotLightU[i].z,
                                       dot(_GodotLightV[i].xy, IN.world) + _GodotLightV[i].z);
                    // Outside the light texture the light adds nothing.
                    if (any(uv < 0.0) || any(uv >= 1.0)) continue;
                    float4 l = UNITY_SAMPLE_TEX2DARRAY_LOD(_GodotLightTex, float3(uv, _GodotLightU[i].w), 0);
                    l.rgb *= _GodotLightColor[i].rgb * _GodotLightColor[i].a;
                    l.rgb *= baseRgb;
                    int mode = (int)_GodotLightMode[i];
                    if (mode == 0) c.rgb += l.rgb * l.a;
                    else if (mode == 1) c.rgb -= l.rgb * l.a;
                    else c.rgb = lerp(c.rgb, l.rgb, l.a);
                }

                c.rgb = saturate(c.rgb);   // fixed-point targets clamp the fragment output before blending
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
