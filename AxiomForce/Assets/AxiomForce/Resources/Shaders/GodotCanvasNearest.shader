// Point-sampling twin of Sprites/Default for Godot's TEXTURE_FILTER_NEAREST draw sites (Phase 5b).
// It reads the texel that contains each UV with Texture2D.Load, so no texture filter is involved at all. A first
// version that snapped the UV to the texel centre and then called tex2D still blended rows vertically (measured
// against an exact nearest-neighbour reference in p5_draw_sprites); Load matches Godot to 198 of 200 rows.
// Blend, vertex colour and _RendererColor work exactly like Sprites/Default (premultiplied alpha, no culling, no depth
// write), so a node's modulate is applied through the same _RendererColor property block as the linear material.
// Needs shader target 4.5 (D3D11, Metal, Vulkan, GLES3.1+).
Shader "AxiomForce/GodotCanvasNearest"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [PerRendererData] _RendererColor ("RendererColor", Color) = (1,1,1,1)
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
            #include "UnityCG.cginc"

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
            };

            fixed4 _Color;
            fixed4 _RendererColor;
            Texture2D _MainTex;
            float4 _MainTex_TexelSize;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color * _RendererColor;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                // Fetch the exact texel that contains this UV (no filtering at all, so the result is pure point sampling).
                int2 size = int2(_MainTex_TexelSize.z + 0.5, _MainTex_TexelSize.w + 0.5);
                int2 texel = clamp(int2(floor(IN.texcoord * float2(size))), int2(0, 0), size - 1);
                fixed4 c = _MainTex.Load(int3(texel, 0)) * IN.color;
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
