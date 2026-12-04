// Unity port of assets/shaders/cyber_scanlines.gdshader (Phase 5b slice 9): a screen-wide scanline and vignette overlay.
// Uniform names are the Godot names with a leading underscore, so game code can call SetShaderParameter("scanline_count", ...).
// SCREEN_UV is built from the world position and the camera rectangle GodotShaderGlobals publishes (_GodotScreenRect).
// The Godot shader overwrites COLOR, so the item's own colour and texture do not matter; its modulate does not either.
// Like Godot's canvas shaders it is unlit by the Godot 2D lights only if the item opts out; this port ignores lights.
Shader "AxiomForce/CyberScanlines"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [PerRendererData] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        _scanline_count ("scanline_count", Float) = 400
        _scanline_opacity ("scanline_opacity", Float) = 0.06
        _vignette_intensity ("vignette_intensity", Float) = 0.4
        _scanline_color ("scanline_color", Color) = (0,0.94,1,1)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha   // Godot's BLEND_MODE_MIX (straight alpha)

        Pass
        {
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "GodotBlend.cginc"

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; float2 world : TEXCOORD1; };

            float _scanline_count;
            float _scanline_opacity;
            float _vignette_intensity;
            float4 _scanline_color;
            float4 _GodotScreenRect;   // left, top, width, height of the camera view in world units

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.world = mul(unity_ObjectToWorld, IN.vertex).xy;
                return OUT;
            }

            // GLSL smoothstep: t = clamp((x - e0) / (e1 - e0), 0, 1); t * t * (3 - 2 * t).
            float gl_smoothstep(float e0, float e1, float x)
            {
                float t = saturate((x - e0) / (e1 - e0));
                return t * t * (3.0 - 2.0 * t);
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                // SCREEN_UV: (0, 0) top left, (1, 1) bottom right of the screen.
                float2 uv = float2((IN.world.x - _GodotScreenRect.x) / _GodotScreenRect.z,
                                   (_GodotScreenRect.y - IN.world.y) / _GodotScreenRect.w);

                // Scanlines
                float scanline = sin(uv.y * _scanline_count * 3.14159) * 0.5 + 0.5;
                float4 line_color = _scanline_color * scanline * _scanline_opacity;

                // Vignette
                float2 uv_center = uv - float2(0.5, 0.5);
                float dist = length(uv_center);
                float vignette = gl_smoothstep(0.3, 0.75, dist) * _vignette_intensity;

                float4 c = line_color + float4(0.0, 0.0, 0.0, vignette);
                return GodotFixedPointOutput(c);   // clamp and convert to 8 bits as Godot's GPU does (GodotBlend.cginc)
            }
            ENDCG
        }
    }
}
