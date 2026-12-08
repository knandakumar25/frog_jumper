using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The values the original gives every canvas-item shader without a uniform: <c>TIME</c> and the screen the <c>SCREEN_UV</c>
    /// built-in is measured against. Published as shader globals before each camera renders.
    /// </summary>
    /// <remarks>
    /// Phase 5b slice 9. <c>_AxTime</c> is <see cref="Seconds"/> wrapped at 3600 and rounded to a float, as the original
    /// does (<c>rendering/limits/time/time_rollover_secs</c>). <c>_AxScreenRect</c> is the camera's visible area in
    /// world units as (left, top, width, height); a shader turns a world position into the original's <c>SCREEN_UV</c> with
    /// <c>((x - left) / width, (top - y) / height)</c>, which works whatever projection tricks the camera uses.
    /// Only orthographic cameras are described (the game has no perspective canvas).
    /// </remarks>
    public static class AxShaderGlobals
    {
        private static readonly int TimeId = Shader.PropertyToID("_AxTime");
        private static readonly int ScreenId = Shader.PropertyToID("_AxScreenRect");

        /// <summary>
        /// Seconds since the game started (<c>TIME</c>). Null follows Unity's <see cref="Time.timeAsDouble"/>; the parity
        /// harness sets it per recorded frame because no real time passes between frames there.
        /// </summary>
        public static double? Override;

        /// <summary>The current <c>TIME</c> in seconds (before the 3600 s wrap).</summary>
        public static double Seconds => Override ?? Time.timeAsDouble;

        /// <summary>Publishes <c>_AxTime</c> and, for an orthographic camera, <c>_AxScreenRect</c>.</summary>
        public static void Upload(Camera? cam)
        {
            Shader.SetGlobalFloat(TimeId, (float)(Seconds % 3600.0));
            if (cam == null || !cam.orthographic) return;
            float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
            Vector3 p = cam.transform.position;
            Shader.SetGlobalVector(ScreenId, new Vector4(p.x - halfW, p.y + halfH, 2f * halfW, 2f * halfH));
        }

        /// <summary><c>ShaderMaterial.set_shader_parameter</c> for a float uniform: the property is the original name with a leading underscore.</summary>
        public static void SetShaderParameter(this Material m, string name, float value) => m.SetFloat("_" + name, value);

        /// <summary><c>set_shader_parameter</c> for a colour uniform.</summary>
        public static void SetShaderParameter(this Material m, string name, Color value) => m.SetColor("_" + name, value);

        /// <summary><c>get_shader_parameter</c> for a float uniform.</summary>
        public static float GetShaderParameterFloat(this Material m, string name) => m.GetFloat("_" + name);
    }
}
