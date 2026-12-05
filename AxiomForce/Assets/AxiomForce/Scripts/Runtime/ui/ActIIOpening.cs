#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// 120-second Act II opening cinematic. Hands off once to Mission 5 (<c>level5</c>).
    /// </summary>
    public sealed class ActIIOpening : CutsceneOverlayBase
    {
        public const double Duration = 120.0;

        public override string SpeechPath { get; set; } = "res://assets/cutscenes/act_ii_opening/dialogue.ogg";
        public override string ArtPath { get; set; } = "res://assets/cutscenes/act_ii_opening/";
        public override double TimelineDuration => Duration;

        protected override string SkipTranslationKey => "ACT_II_SKIP";
        protected override string DefaultSkipText => "Skip";
        protected override float SubtitleTopAnchor => 0.76f;
        protected override string NextScenePath => LevelCatalog.ScenePath(5);

        private static readonly double[] Starts = { 0, 8, 20, 32, 44, 56, 68, 80, 92, 104, 110, 114 };
        private static readonly string[] Lines =
        {
            "",
            "SURYA: The crossing is open. I thought that meant they could finally go home. Why is no one moving?",
            "AXIOM-7: Their identities are marked invalid. Transit, food distribution, shelter access—all refused. The district recognizes their bodies, but denies that they belong here.",
            "OCEANUS: They survived the wall. Now they have to prove they exist before someone will give them water. Stay with us. We’ll find another way.",
            "TITAN: No chains. No prison doors. Just a light that says no, and a city trained to look away.",
            "AURA: The scanners aren’t losing their names. Something upstream is removing them. Every rejection carries the same command signature.",
            "MIRAGE: There’s a service passage beneath the processing hall. No public entrance, no queue. That’s usually where they hide the useful doors.",
            "AXIOM-7: District identity registry. It controls the exclusion list and holds the original records. Destroying it could erase the only evidence these people have left.",
            "KAITO: Then we keep the records intact. Get inside, recover their identities, and stop the registry from locking them out again.",
            "SURYA: I’ll keep this queue safe. Bring their names back.",
            "KAITO: All of them. Squad—move.",
            ""
        };

        protected override CutsceneStageBase CreateStage(GameObject stageGo) => stageGo.AddComponent<ActIIStage>();

        protected override void ApplyTimeline(double seconds) => SetSubtitleFromSchedule(seconds, Starts, Lines);
    }
}
