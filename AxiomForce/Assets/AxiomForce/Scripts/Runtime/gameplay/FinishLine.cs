using System.Collections;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Level goal trigger matching Godot's <c>finish.gd</c>: stops movement, unlocks the next level,
    /// updates <see cref="SessionManager"/>, and opens <see cref="CyberVictoryScorecard"/>.
    /// </summary>
    public sealed class FinishLine : MonoBehaviour
    {
        public int CurrentLevelNumber = 1;
        public string NextScenePath = "";
        public Vector2 TriggerSize = new(44f, 43f);
        public Vector2 TriggerOffset = new(0f, 10.5f);

        private GodotArea2D? _area;
        private GodotAudioStreamPlayer? _finishAudio;
        private bool _triggered;

        private void Awake()
        {
            _area = GetComponent<GodotArea2D>() ?? gameObject.AddComponent<GodotArea2D>();
            var colTransform = transform.Find("CollisionShape2D");
            if (colTransform != null)
            {
                var col = colTransform.GetComponent<GodotCollisionShape2D>()
                    ?? colTransform.gameObject.AddComponent<GodotCollisionShape2D>();
                col.Kind = GodotShapeKind.Rectangle;
                col.Size = TriggerSize;
                col.Position = TriggerOffset;
            }
            _area.RebuildShapes();
            _finishAudio = transform.Find("FinishAudio")?.GetComponent<GodotAudioStreamPlayer>();
            _area.BodyEntered += OnBodyEntered;
        }

        private void OnBodyEntered(GodotCollisionNode2D? body)
        {
            if (_triggered || body is not GodotCharacterBody2D) return;
            _triggered = true;

            if (Global.Instance != null)
            {
                Global.Instance.ReachedFinish = true;
                Global.Instance.UnlockNextLevel(CurrentLevelNumber);
            }

            body.GetComponent<BaseCharacter>()?.StopMovement();
            _finishAudio?.Play();

            var gameManager = FindAnyObjectByType<LevelGameManager>();
            if (gameManager != null)
                _ = gameManager.SaveScoreAsync(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);

            if (SessionManager.Instance is { CurrentSessionId: > 0 } session)
                _ = session.UpdateSessionAsync(session.CurrentSessionId, CurrentLevelNumber + 1, 0, 0);

            var scorecard = FindAnyObjectByType<CyberVictoryScorecard>();
            if (scorecard != null)
            {
                int totalPoints = gameManager?.Points ?? 0;
                var hud = FindAnyObjectByType<CyberCombatHud>();
                int maxCombo = hud?.ComboCount ?? 1;
                var player = FindAnyObjectByType<CyberShogun>();
                string opTitle = player?.ActiveProfile != null
                    ? $"{player.ActiveProfile.CivilianName.ToUpperInvariant()} // {player.ActiveProfile.DisplayName.ToUpperInvariant()}"
                    : "KAITO KUROGANE // CYBER SHOGUN";
                scorecard.ShowScorecard(totalPoints, maxCombo, opTitle);
                return;
            }

            StartCoroutine(FallbackAdvanceRoutine());
        }

        private IEnumerator FallbackAdvanceRoutine()
        {
            yield return new WaitForSeconds(3.0f);
            if (Global.Instance != null) Global.Instance.ReachedFinish = false;
        }
    }
}
