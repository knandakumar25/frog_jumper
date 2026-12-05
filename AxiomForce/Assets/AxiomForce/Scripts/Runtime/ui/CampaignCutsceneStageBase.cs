#nullable enable
using AxiomForce.GodotCompat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Shared <see cref="CutsceneStageBase"/> for later-campaign intro/aftermath stages backed by
    /// <see cref="CampaignArtwork"/> (<c>cyber_grave</c> through <c>judgment_day</c>).
    /// </summary>
    public abstract class CampaignCutsceneStageBase : CutsceneStageBase
    {
        protected abstract string Family { get; }
        protected abstract float TimelineLength { get; }
        protected virtual bool IsAftermath => false;
        protected virtual bool DrawBaseLayer => true;
        protected virtual string BackdropHex => "03070d";

        public override bool ResourcesAvailable => CampaignArtwork.Available(Family, ArtPath);

        protected virtual float[] ShotTimes => DefaultShotTimes;
        protected virtual Vector2[] CameraTargets => DefaultCameraTargets;
        protected virtual float[] CameraZooms => DefaultCameraZooms;

        private static readonly float[] DefaultShotTimes = { 0f, 10f, 20f, 30f, 40f, 50f, 60f, 70f, 80f, 90f };
        private static readonly Vector2[] DefaultCameraTargets =
        {
            new(960f, 540f), new(820f, 540f), new(1120f, 540f), new(740f, 540f),
            new(1180f, 535f), new(1020f, 540f), new(640f, 530f), new(820f, 545f), new(960f, 540f)
        };
        private static readonly float[] DefaultCameraZooms =
        {
            1.04f, 1.15f, 1.18f, 1.18f, 1.16f, 1.16f, 1.14f, 1.18f, 1.06f
        };

        protected override void DrawStage(GodotCanvas canvas)
        {
            DrawBackdrop(canvas, Hex(BackdropHex));
            float t = Mathf.Clamp(Seconds, 0f, TimelineLength);
            float[] times = ShotTimes;
            Vector2[] targets = CameraTargets;
            float[] zooms = CameraZooms;

            int shot = 0;
            while (shot < targets.Length - 1 && shot + 1 < times.Length && t >= times[shot + 1]) shot++;
            float start = times[shot];
            float end = shot + 1 < times.Length ? times[shot + 1] : TimelineLength;
            float u = end > start ? Mathf.Clamp01((t - start) / (end - start)) : 1f;
            float s = SmoothStep(0f, 1f, u);

            int next = Mathf.Min(shot + 1, targets.Length - 1);
            Vector2 camPos = Vector2.Lerp(targets[shot], targets[next], s * 0.25f);
            camPos = CampaignArtwork.Focus(ArtPath, Seconds, camPos);
            float camZoom = Mathf.Lerp(zooms[shot], zooms[next], s * 0.25f);

            DrawSetFitTransform(canvas, camPos, camZoom);
            CampaignArtwork.DrawEnvironment(canvas, Family, Seconds, aftermath: IsAftermath, drawBase: DrawBaseLayer);
            DrawMidground(canvas, t, shot);
            CampaignArtwork.DrawSquad(canvas, ArtPath, Seconds);
        }

        protected virtual void DrawMidground(GodotCanvas canvas, float t, int shot) { }
    }
}
