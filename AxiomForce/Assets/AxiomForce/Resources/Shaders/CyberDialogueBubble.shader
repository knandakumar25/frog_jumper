// Unity port of assets/shaders/cyber_dialogue_bubble.shader (Phase 5b slice 9): the holographic dialogue panel.
// Uniform names are the original names with a leading underscore (SetShaderParameter("transmission_pulse", ...)).
// TIME is _AxTime (AxShaderGlobals); UV is the mesh UV, which for the original's nine-patch is the texture UV of each patch.
// In the original's canvas_item fragment(), COLOR on entry is vertex colour x modulate x texture, and the shader ends with
// COLOR = final_color * COLOR, so the texture is multiplied in twice; this port does the same (colour below).
// Lights are not applied to this shader (the original's Light2D would add; the panel sits on a UI layer).
Shader "AxiomForce/CyberDialogueBubble"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [PerRendererData] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        _base_tint ("base_tint", Color) = (0.015,0.025,0.05,0.92)
        _border_glow_color ("border_glow_color", Color) = (0,0.94,1,1)
        _accent_color ("accent_color", Color) = (0,1,0.55,1)
        _scanline_frequency ("scanline_frequency", Float) = 220
        _scanline_speed ("scanline_speed", Float) = 2
        _scanline_opacity ("scanline_opacity", Float) = 0.07
        _transmission_pulse ("transmission_pulse", Float) = 0
        _glitch_intensity ("glitch_intensity", Float) = 0
        _aberration_amount ("aberration_amount", Float) = 0.003
        _sweep_speed ("sweep_speed", Float) = 0.6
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
            #include "UnityCG.cginc"
            #include "AxBlend.cginc"

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; };

            Texture2D _MainTex;
            SamplerState sampler_MainTex;
            float4 _RendererColor;
            float4 _border_glow_color;
            float4 _accent_color;
            float _scanline_frequency;
            float _scanline_speed;
            float _scanline_opacity;
            float _transmission_pulse;
            float _glitch_intensity;
            float _aberration_amount;
            float _sweep_speed;
            float _AxTime;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _RendererColor;
                return OUT;
            }

            // GLSL smoothstep: t = clamp((x - e0) / (e1 - e0), 0, 1); t * t * (3 - 2 * t). Works for e0 > e1 as well.
            float gl_smoothstep(float e0, float e1, float x)
            {
                float t = saturate((x - e0) / (e1 - e0));
                return t * t * (3.0 - 2.0 * t);
            }

            float4 samp(float2 uv) { return _MainTex.Sample(sampler_MainTex, uv); }

            fixed4 frag(v2f IN) : SV_Target
            {
                float TIME = _AxTime;
                // The mesh UV has v up from the bottom; the original's UV has v down from the top.
                float2 uv = float2(IN.texcoord.x, 1.0 - IN.texcoord.y);

                // COLOR on entry: vertex colour x modulate x texture (the original multiplies the texture in before fragment()).
                float4 COLOR = IN.color * samp(IN.texcoord);

                // Subtle holographic glitch jitter
                if (_glitch_intensity > 0.01)
                {
                    float glitch_noise = sin(uv.y * 80.0 + TIME * 45.0) * _glitch_intensity * 0.012;
                    if (frac(sin(dot(float2(TIME, uv.y), float2(12.9898, 78.233))) * 43758.5453) > 0.85)
                        uv.x += glitch_noise;
                }

                // Chromatic aberration sampling of texture (the original UV back to Unity UV for the lookups)
                float ab_offset = _aberration_amount * (1.0 + _transmission_pulse * 0.5);
                float4 tex_r = samp(float2(uv.x - ab_offset, 1.0 - uv.y));
                float4 tex_g = samp(float2(uv.x, 1.0 - uv.y));
                float4 tex_b = samp(float2(uv.x + ab_offset, 1.0 - uv.y));
                float4 tex_color = float4(tex_r.r, tex_g.g, tex_b.b, tex_g.a);

                // Animated vertical scanlines
                float scanline = sin(uv.y * _scanline_frequency + TIME * _scanline_speed) * 0.5 + 0.5;
                float4 scanline_effect = _border_glow_color * scanline * _scanline_opacity;

                // Diagonal holographic light-sweep beam
                float sweep_pos = frac(TIME * _sweep_speed);
                float diagonal = uv.x * 0.7 + uv.y * 0.3;
                float sweep_dist = abs(diagonal - sweep_pos * 1.4);
                float sweep = gl_smoothstep(0.12, 0.0, sweep_dist) * (0.15 + _transmission_pulse * 0.12);

                // Dynamic edge pulse
                float pulse = (sin(TIME * 4.0) * 0.5 + 0.5) * _transmission_pulse * 0.35;
                float4 edge_boost = _border_glow_color * pulse * tex_color.a;

                // Composite holographic panel
                float4 final_color = tex_color;
                final_color.rgb += scanline_effect.rgb;
                final_color.rgb += (_border_glow_color.rgb * sweep);
                final_color.rgb += edge_boost.rgb;

                // Subtle audio transmission glow on green/cyan channels
                if (_transmission_pulse > 0.05)
                    final_color.rgb += _accent_color.rgb * _transmission_pulse * 0.08 * scanline;

                float4 c = final_color * COLOR;
                return AxFixedPointOutput(c);   // clamp and convert to 8 bits as the original's GPU does (AxBlend.cginc)
            }
            ENDCG
        }
    }
}
