using System;

/// <summary>The original's <c>Input.MouseModeEnum</c>, in the original's order.</summary>
public enum AxMouseMode
{
    /// <summary>Cursor shown and free.</summary>
    Visible,
    /// <summary>Cursor hidden, free.</summary>
    Hidden,
    /// <summary>Cursor hidden and locked to the window centre.</summary>
    Captured,
    /// <summary>Cursor shown, kept inside the window.</summary>
    Confined,
    /// <summary>Cursor hidden, kept inside the window.</summary>
    ConfinedHidden,
}

/// <summary>
/// What <see cref="CinematicOwnership"/> reads and changes outside itself: the mouse mode and the Global autoload's
/// control-prompt bar. The Unity side implements it (<c>UnityCinematicUiHost</c>); tests use a fake.
/// </summary>
public interface ICinematicUiHost
{
    /// <summary><c>Input.MouseMode</c>.</summary>
    AxMouseMode MouseMode { get; set; }

    /// <summary>Whether the Global autoload exists (<c>GetNodeOrNull("/root/Global")</c> is not null).</summary>
    bool GlobalPresent { get; }

    /// <summary>Whether Global's prompt label is visible in the tree, or null when Global has no prompt label.</summary>
    bool? PromptVisibleInTree { get; }

    /// <summary>Global's <c>set_control_prompt_visible</c> (shows or hides the prompt bar's canvas layer).</summary>
    void SetControlPromptVisible(bool visible);

    /// <summary>Whether the owning node still exists and is in the tree (<c>IsInstanceValid(owner) &amp;&amp; owner.IsInsideTree()</c>).</summary>
    bool OwnerInTree { get; }
}

/// <summary>
/// Captures the cursor and menu-help state for one cinematic and restores it on every exit path.
/// Port of <c>frog_jumper/scripts/ui/CinematicOwnership.cs</c>, with the original's engine calls behind
/// <see cref="ICinematicUiHost"/>. UNITY PORT (Phase 5).
/// </summary>
/// <remarks>
/// The subtitle layout helpers are split: <see cref="SubtitleAnchors"/> holds the anchor values (the Control layout port
/// applies them) and <see cref="SubtitleFont(float, int)"/> is the font-size rule on plain numbers.
/// </remarks>
public sealed class CinematicOwnership
{
    private readonly ICinematicUiHost _host;
    private readonly AxMouseMode _mouse;
    private readonly bool _promptVisible;
    private bool _restored;

    /// <summary>Captures before presentation mutates global UI: shows the cursor and hides the control prompt.</summary>
    public CinematicOwnership(ICinematicUiHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _mouse = host.MouseMode;
        // The original: prompt?.IsVisibleInTree() ?? true, where prompt is null when Global or its label is missing.
        _promptVisible = (host.GlobalPresent ? host.PromptVisibleInTree : null) ?? true;
        host.MouseMode = AxMouseMode.Visible;
        if (host.GlobalPresent) host.SetControlPromptVisible(false);
    }

    /// <summary>Restores exactly the captured state, once; repeated teardown cannot overwrite a later owner.</summary>
    public void Restore()
    {
        if (_restored) return;
        _restored = true;
        _host.MouseMode = _mouse;
        if (_host.OwnerInTree && _host.GlobalPresent) _host.SetControlPromptVisible(_promptVisible);
    }

    /// <summary>
    /// The shared subtitle panel bounds (<c>LayoutSubtitles</c>): anchors 0.08 to 0.92 across and 0.77 to 0.96
    /// down, all offsets and the minimum size 0, leaving room for shot composition and letterboxing.
    /// </summary>
    public static readonly (float Left, float Top, float Right, float Bottom) SubtitleAnchors = (.08f, .77f, .92f, .96f);

    /// <summary>
    /// Subtitle font size that keeps at least 14 physical pixels after canvas stretching in a small window: 14 scaled by
    /// canvas width over window width, at least 22 and at most 56.
    /// </summary>
    /// <param name="canvasWidth">The viewport's visible width in canvas pixels (<c>GetViewportRect().Size.X</c>).</param>
    /// <param name="windowWidth">The window's width in physical pixels (<c>GetWindow().Size.X</c>).</param>
    public static int SubtitleFont(float canvasWidth, int windowWidth)
    {
        float window = Math.Max(1, windowWidth);
        float size = Math.Max(22f, 14 * canvasWidth / window);
        // The original's Mathf.RoundToInt is (int)MathF.Round: halves go to the even neighbour.
        return Math.Clamp((int)MathF.Round(size), 22, 56);
    }
}
