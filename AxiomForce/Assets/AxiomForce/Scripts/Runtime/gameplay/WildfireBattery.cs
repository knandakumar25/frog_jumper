#nullable enable
using System.Linq;
using TMPro;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Stationary siege emplacement with two separately destructible relays and a shielded melee core.</summary>
    public sealed class WildfireBattery : MonoBehaviour
    {
        public ConcreteWildfireMission Mission = null!;
        public WildfireEncounter Reinforcements = null!;
        public PalaceObjective Core { get; private set; } = null!;
        public PalaceObjective[] Relays { get; private set; } = System.Array.Empty<PalaceObjective>();
        public bool Destroyed => Mission != null && Mission.Progress.Has("battery:core");
        public bool EncounterActive => !Destroyed && Mission != null && Mathf.Abs(Mission.Player.GlobalPosition.x - Position.x) < 1350f;

        private Vector2 _position;
        private TMP_Text? _status;
        private TMP_Text? _coreLabel;

        public Vector2 Position
        {
            get => _position;
            set
            {
                _position = value;
                transform.localPosition = Phase11Helper.ToUnity(value.x, value.y);
            }
        }

        private void Awake()
        {
            WildfireVisual.AddSprite(transform, "battery", new Vector2(400f, 230f), new Vector2(0f, -108f));

            var coreGo = new GameObject("Core");
            coreGo.transform.SetParent(transform, false);
            Core = coreGo.AddComponent<PalaceObjective>();
            Core.Kind = "Beacon";
            Core.ShieldCharges = 2;
            Core.SetSpawnPosition(Position);
            _coreLabel = AddWorldLabel(coreGo.transform, "WF_BATTERY_CORE", "CORE / DESTROY BOTH POWER RELAYS");
            Core.Neutralized += OnCoreDestroyed;

            Relays = new[] { CreateRelay("west", -460f), CreateRelay("east", 460f) };
        }

        private PalaceObjective CreateRelay(string id, float offsetX)
        {
            var go = new GameObject("Relay_" + id);
            go.transform.SetParent(transform, false);
            var relay = go.AddComponent<PalaceObjective>();
            relay.Kind = "Beacon";
            relay.SetSpawnPosition(Position + new Vector2(offsetX, 0f));
            relay.Neutralized += () =>
            {
                if (!Mission.Progress.Complete("relay:" + id)) return;
                Core.HitShield();
                if (!Core.Shielded && _coreLabel != null)
                    _coreLabel.text = WildfireText.Get("WF_CORE_EXPOSED", "CORE EXPOSED / ATTACK");
                Reinforcements?.Activate();
            };
            AddWorldLabel(go.transform, "WF_BATTERY_RELAY", "POWER RELAY");
            return relay;
        }

        private static TMP_Text AddWorldLabel(Transform parent, string key, string fallback)
        {
            var go = new GameObject("RoleLabel");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Phase11Helper.ToUnity(0f, -150f);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = WildfireText.Get(key, fallback);
            CodeLevel.SetUpWorldLabel(tmp);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(1f, 0.812f, 0.541f);
            return tmp;
        }

        public void BindHud(Transform root)
        {
            var go = new GameObject("BatteryStatus");
            go.transform.SetParent(root, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(-350f, -220f);
            rect.offsetMax = new Vector2(350f, -175f);
            _status = go.AddComponent<TextMeshProUGUI>();
            _status.fontSize = 20f;
            _status.alignment = TextAlignmentOptions.Center;
            _status.color = new Color(1f, 0.812f, 0.541f);
            _status.raycastTarget = false;
        }

        private void FixedUpdate() => StepPhysics(AxPhysicsWorld.StepSeconds);

        public void StepPhysics(float dt)
        {
            if (Mission == null || Mission.GameplaySuspended) return;
            if (EncounterActive && Relays.Any(r => r.Collected) && Reinforcements != null && !Reinforcements.Completed)
                Reinforcements.Activate();
            if (_status == null) return;
            _status.gameObject.SetActive(EncounterActive);
            if (!EncounterActive) return;
            string phase = Mission.Artillery.WarningRemaining > 0f
                ? WildfireText.Get("WF_BATTERY_SHELLING", "SHELLING — leave the orange markers")
                : WildfireText.Get("WF_BATTERY_RECOVERY", "RECOVERY — attack the relays / exposed core");
            _status.text = $"{WildfireText.Get("WF_BATTERY", "SIEGE BATTERY")}  {Core.CurrentHealth:0}/210  |  " +
                $"{WildfireText.Get("WF_RELAYS", "RELAYS")} {Relays.Count(r => r.Collected)}/2\n{phase}";
        }

        private void OnCoreDestroyed()
        {
            if (!Mission.Progress.Complete("battery:core")) return;
            Mission.Artillery.StopForever();
            Mission.ShowDialogue(WildfireText.Get("WF_BATTERY_DOWN", "Battery destroyed. Break the final barrier and secure the last evacuation route."), 7f);
        }
    }
}
