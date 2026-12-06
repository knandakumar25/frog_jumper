using System;
using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce.Tests.Parity
{
    /// <summary>An event the scene wants in <c>events.jsonl</c> (sound, pause, ...): a type plus key/value fields; the runner adds the tick.</summary>
    public sealed class ParityEvent
    {
        /// <summary>Event type, for example <c>audio_start</c>, <c>pause</c> or <c>input</c>.</summary>
        public string Type = "";

        /// <summary>Fields written after the type; values are bool, int, float or string.</summary>
        public readonly SortedDictionary<string, object> Fields = new(StringComparer.Ordinal);

        /// <summary>
        /// The frame to write instead of the current tick, for events Godot logs outside a tick: -1 for emitters seeded
        /// while the scene is built, before the recorder starts counting.
        /// </summary>
        public int? Frame;
    }

    /// <summary>
    /// The Unity twin of one Godot parity test scene (<c>parity/godot/tests/&lt;id&gt;.tscn</c>). The runner builds it,
    /// calls <see cref="Tick"/> once per 1/60 s tick, and reads its tracked nodes and events.
    /// </summary>
    /// <remarks>
    /// The twin must do the same thing as the Godot scene as a function of the tick number, so both engines
    /// compute the same values. Tracked nodes are the scene's <see cref="IParityTrackable"/> components in
    /// depth-first order (sibling order = Godot's child order), which is the order Godot's recorder writes them.
    /// </remarks>
    public interface IParityScene
    {
        /// <summary>The root GameObject; destroyed when the run ends.</summary>
        GameObject Root { get; }

        /// <summary>The camera whose view is recorded (the twin of the scene's current <c>Camera2D</c>). The runner sets its size and render target.</summary>
        Camera Camera { get; }

        /// <summary>Runs the scene's per-tick logic for tick <paramref name="tick"/> (Godot's <c>_physics_process</c>); called after the tick's input steps.</summary>
        void Tick(int tick);

        /// <summary>Delivers one input step (press or release of a Godot input action) before the tick runs.</summary>
        void Input(string action, bool pressed, float strength);

        /// <summary>Returns and clears the events produced since the last call.</summary>
        IReadOnlyList<ParityEvent> DrainEvents();
    }

    /// <summary>
    /// Optional for a twin: work Godot does in the idle step of a tick, after the recorder has written the tick's
    /// trace (in the physics step) and before the frame is drawn, such as the current Camera2D's update.
    /// </summary>
    public interface IParityPostTrace
    {
        /// <summary>Runs the idle-step work for tick <paramref name="tick"/>; the runner calls it after the trace line.</summary>
        void AfterTrace(int tick);
    }

    /// <summary>
    /// Optional for a twin whose Godot scene draws a CanvasLayer above its WorldEnvironment glow, such as the
    /// autoload prompt banner. Production draws that layer as a screen overlay after the camera's post effects; the
    /// capture reproduces this by rendering the base canvases with the overlay hidden, then the overlay over that image.
    /// </summary>
    public interface IParityOverlay
    {
        /// <summary>Hides the overlay so the base camera draws only the screen and its post effects.</summary>
        void HideOverlay();

        /// <summary>
        /// Draws the overlay over the finished base image already in <paramref name="target"/>, with
        /// <paramref name="baseCamera"/>'s projection, and leaves the result in <paramref name="target"/>.
        /// </summary>
        void RenderOverlay(Camera baseCamera, RenderTexture target);

        /// <summary>Shows every canvas again for the next tick's game logic and layout.</summary>
        void ShowAll();
    }

    /// <summary>Maps a job id to the factory that builds its Unity twin.</summary>
    public static class ParitySceneRegistry
    {
        private static readonly Dictionary<string, Func<IParityScene>> Factories = new()
        {
            ["p5_smoke"] = () => new SmokeParityScene(),
            ["p5_draw_shapes"] = () => new ShapesParityScene(),
            ["p5_draw_aa"] = () => new AaParityScene(),
            ["p5_draw_textures"] = () => new TexturesParityScene(),
            ["p5_draw_nodes"] = () => new NodesParityScene(),
            ["p5_draw_animated"] = () => new AnimatedParityScene(),
            ["p5_draw_texrect"] = () => new TexRectParityScene(),
            ["p5_draw_lights"] = () => new LightsParityScene(),
            ["p5_draw_shaders"] = () => new ShadersParityScene(),
            ["p5_draw_text"] = () => new TextParityScene(),
            ["p5_draw_label"] = () => new LabelParityScene(),
            ["p5_draw_outline"] = () => new OutlineParityScene(),
            ["p5_draw_rich"] = () => new RichParityScene(),
            ["p5_canvas_layer"] = () => new CanvasLayerParityScene(),
            ["p5_physics_bodies"] = () => new PhysicsBodiesParityScene(),
            ["p5_physics_areas"] = () => new PhysicsAreasParityScene(),
            ["p5_camera"] = () => new CameraParityScene(),
            ["p5_particles"] = () => new ParticlesParityScene(),
            ["p5_draw_sprites"] = () => new SpritesParityScene(),
            ["p5_audio"] = () => new AudioParityScene(),
            ["p5_campaign_art"] = () => new CampaignArtParityScene(),
            ["p5_color_probe"] = () => new ColorProbeParityScene(),
            ["p5_alpha_probe"] = () => new AlphaProbeParityScene(),
            ["p7_ui"] = () => new Phase7UiParityScene(),
            ["p8_selectors"] = () => new Phase8SelectorParityScene(),
            ["p8_menu"] = () => new Phase8MenuParityScene(),
            ["p8_transitions"] = () => new Phase8TransitionParityScene(),
            ["p8_screens"] = () => new Phase8ScreensParityScene(),
            ["p9_player"] = () => new Phase9PlayerParityScene(),
            ["p9_hud"] = () => new Phase9HudParityScene(),
            ["p10_bosses"] = () => new Phase10BossParityScene(),
            ["p11_missions"] = () => new Phase11MissionParityScene(),
            ["p12_later"] = () => new Phase12LaterParityScene(),
            ["p13_cutscenes"] = () => new Phase13CutsceneParityScene(),
            ["p14_world"] = () => new Phase14WorldParityScene(),
            ["act_ii_end_screen"] = () => new Phase15ActScreensParityScene(actThree: false),
            ["act_iii_start_screen"] = () => new Phase15ActScreensParityScene(actThree: true),
        };

        /// <summary>True when a twin exists for <paramref name="jobId"/>.</summary>
        public static bool Has(string jobId) => Factories.ContainsKey(jobId);

        /// <summary>The job ids that have a twin, sorted.</summary>
        public static IReadOnlyList<string> Ids()
        {
            var ids = new List<string>(Factories.Keys);
            ids.Sort(StringComparer.Ordinal);
            return ids;
        }

        /// <summary>Builds the twin for <paramref name="jobId"/>.</summary>
        public static IParityScene Create(string jobId) => Factories[jobId]();
    }
}
