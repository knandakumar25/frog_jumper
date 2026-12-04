using System;
using UnityEngine;

/// <summary>
/// The Unity side of <see cref="ICinematicUiHost"/>: Godot's mouse mode on Unity's <see cref="Cursor"/>, and the Global
/// autoload's control-prompt bar through <see cref="ControlPrompt"/>. UNITY PORT (Phase 5).
/// </summary>
/// <remarks>
/// The Global autoload is ported in a later phase. Until it sets <see cref="ControlPrompt"/>, Global counts as absent,
/// which is what Godot's code does when <c>/root/Global</c> is missing (the prompt is left alone).
/// </remarks>
public sealed class UnityCinematicUiHost : ICinematicUiHost
{
    /// <summary>Global's prompt bar: whether its label is visible in the tree (null when there is no label), and its setter.</summary>
    public interface IControlPrompt
    {
        /// <summary><c>_prompt_label.IsVisibleInTree()</c>, or null when the label is missing.</summary>
        bool? LabelVisibleInTree { get; }

        /// <summary><c>set_control_prompt_visible</c>.</summary>
        void SetVisible(bool visible);
    }

    /// <summary>The Global autoload's prompt bar, set by Global once it is ported; null means no Global.</summary>
    public static IControlPrompt? ControlPrompt;

    private readonly GameObject? _owner;

    /// <summary>Creates the host for a cinematic owned by <paramref name="owner"/>.</summary>
    public UnityCinematicUiHost(GameObject? owner) => _owner = owner;

    /// <inheritdoc />
    public GodotMouseMode MouseMode { get => GodotMouse.Mode; set => GodotMouse.Mode = value; }

    /// <inheritdoc />
    public bool GlobalPresent => ControlPrompt != null;

    /// <inheritdoc />
    public bool? PromptVisibleInTree => ControlPrompt?.LabelVisibleInTree;

    /// <inheritdoc />
    public void SetControlPromptVisible(bool visible) => ControlPrompt?.SetVisible(visible);

    /// <inheritdoc />
    public bool OwnerInTree => _owner != null && _owner.activeInHierarchy;
}

/// <summary>Godot's <c>Input.MouseMode</c> on Unity's <see cref="Cursor"/> (visibility and lock state).</summary>
public static class GodotMouse
{
    /// <summary>
    /// The current mode. Setting it shows or hides the cursor and locks (Captured) or confines (Confined modes) it.
    /// Reading maps Unity's state back, so a mode set here reads back unchanged.
    /// </summary>
    public static GodotMouseMode Mode
    {
        get => (Cursor.lockState, Cursor.visible) switch
        {
            (CursorLockMode.Locked, _) => GodotMouseMode.Captured,
            (CursorLockMode.Confined, true) => GodotMouseMode.Confined,
            (CursorLockMode.Confined, false) => GodotMouseMode.ConfinedHidden,
            (_, false) => GodotMouseMode.Hidden,
            _ => GodotMouseMode.Visible,
        };
        set
        {
            Cursor.visible = value is GodotMouseMode.Visible or GodotMouseMode.Confined;
            Cursor.lockState = value switch
            {
                GodotMouseMode.Captured => CursorLockMode.Locked,
                GodotMouseMode.Confined or GodotMouseMode.ConfinedHidden => CursorLockMode.Confined,
                _ => CursorLockMode.None,
            };
        }
    }
}
