using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Instantiates the active player prefab (<c>cyber_shogun</c> or <c>main_character</c>) from
    /// <see cref="Global.SelectedCharacter"/> and attaches a smoothed <see cref="GodotCamera2D"/>.
    /// </summary>
    public sealed class CharacterSpawner : MonoBehaviour
    {
        /// <summary>Spawned player instance.</summary>
        public BaseCharacter? Character { get; private set; }

        private void Start() => SpawnCharacter();

        /// <summary>Spawns the selected character prefab at this spawner's position and frees the spawner.</summary>
        public void SpawnCharacter()
        {
            string selected = Global.Instance?.SelectedCharacter ?? OperativeRoster.Starter;
            string prefabName = selected == "Cyber Shogun" ? "cyber_shogun" : "main_character";
            var prefab = Resources.Load<GameObject>($"Phase9/{prefabName}");
            if (prefab == null) return;

            var instance = Instantiate(prefab, transform.position, Quaternion.identity, transform.parent);
            Character = instance.GetComponent<BaseCharacter>();

            var camGo = new GameObject("Camera2D");
            camGo.transform.SetParent(instance.transform, false);
            var cam = camGo.AddComponent<GodotCamera2D>();
            cam.Enabled = true;
            cam.Zoom = new Vector2(0.5f, 0.5f);
            cam.PositionSmoothingEnabled = true;
            cam.PositionSmoothingSpeed = 10.0f;

            Destroy(gameObject);
        }
    }
}
