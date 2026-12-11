#nullable enable
using System;
using System.Linq;
using TMPro;
using AxiomForce.Compat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Invulnerable local evacuation vignette: lock all route fires safe, then walk into shelter.</summary>
    public sealed class WildfireRescueGroup : MonoBehaviour
    {
        public string Id = "";
        public ConcreteWildfireMission Mission = null!;
        public string[] Conditions = Array.Empty<string>();
        public AbilityGate[] RouteFires = Array.Empty<AbilityGate>();
        public Vector2 ShelterOffset = new Vector2(440f, 0f);

        public bool Evacuated => Mission != null && Mission.Progress.Has("rescue:" + Id);
        public bool RouteSecured { get; private set; }

        public string StatusText
        {
            get
            {
                if (Evacuated) return WildfireText.Get("WF_SHELTER_SAFE", "EVACUATED / SHELTER REACHED");
                if (RouteSecured) return WildfireText.Get("WF_SHELTER_MOVING", "CIVILIANS MOVING / ENTERING SHELTER");
                string? defense = Conditions.FirstOrDefault(id => id.StartsWith("encounter:", StringComparison.Ordinal) && !Mission.Progress.Has(id));
                if (defense != null)
                    return WildfireText.Get("WF_RESCUE_DEFENDERS", "{count} LOCAL DEFENDERS / {group}")
                        .Replace("{count}", Mission.RemainingDefenders(defense).ToString())
                        .Replace("{group}", defense.Substring(10));
                if (Conditions.Any(id => id.StartsWith("barrier:", StringComparison.Ordinal) && !Mission.Progress.Has(id)))
                    return WildfireText.Get("WF_RESCUE_BARRIER", "ROUTE BLOCKED / APEX TITAN: SLAM / {ability}").Replace("{ability}", Mission.AbilityControl);
                if (Conditions.Any(id => !Mission.Progress.Has(id)))
                    return WildfireText.Get("WF_RESCUE_BATTERY", "ROUTE UNDER FIRE / DESTROY THE SIEGE BATTERY CORE");
                if (RouteFires.Any(fire => !fire.Cleared))
                    return WildfireText.Get("WF_RESCUE_FIRE", "ROUTE FIRE / OCEANUS: TIDAL TORRENT / {ability}").Replace("{ability}", Mission.AbilityControl);
                return WildfireText.Get("WF_RESCUE_READY", "ROUTE SAFE / PREPARING EVACUATION");
            }
        }

        private Vector2 _position;
        private GameObject _family = null!;
        private TMP_Text _instructions = null!;
        private AxCanvasItem? _canvasItem;
        private float _travel;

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
            _family = new GameObject("Family");
            _family.transform.SetParent(transform, false);
            WildfireVisual.AddSprite(_family.transform, "civilians", new Vector2(160f, 110f), new Vector2(0f, -50f));

            var shelter = new GameObject("Shelter");
            shelter.transform.SetParent(transform, false);
            shelter.transform.localPosition = Phase11Helper.ToUnity(ShelterOffset.x, ShelterOffset.y);
            WildfireVisual.AddSprite(shelter.transform, "shelter", new Vector2(240f, 210f), new Vector2(0f, -95f));

            var textGo = new GameObject("RouteInstructions");
            textGo.transform.SetParent(transform, false);
            textGo.transform.localPosition = Phase11Helper.ToUnity(0f, -180f);
            _instructions = textGo.AddComponent<TextMeshPro>();
            CodeLevel.SetUpWorldLabel((TextMeshPro)_instructions);
            _instructions.alignment = TextAlignmentOptions.Center;
            _instructions.color = new Color(0.467f, 0.937f, 1f);

            _canvasItem = gameObject.AddComponent<AxCanvasItem>();
            _canvasItem.Draw = DrawCanvas;
            Redraw();
        }

        private void FixedUpdate() => StepPhysics(AxPhysicsWorld.StepSeconds);

        public void StepPhysics(float dt)
        {
            if (Mission == null || Mission.GameplaySuspended) return;
            _instructions.text = StatusText;
            if (Evacuated) return;
            if (!RouteSecured)
            {
                if (!Conditions.All(Mission.Progress.Has) || !RouteFires.All(fire => fire.Cleared)) return;
                foreach (var fire in RouteFires) fire.SecureForEvacuation();
                RouteSecured = true;
                Mission.Progress.Complete("route:" + Id);
                Redraw();
            }
            float targetLen = ShelterOffset.magnitude;
            _travel = Mathf.MoveTowards(_travel, targetLen, 80f * dt);
            Vector2 familyPos = targetLen > 0.001f ? ShelterOffset.normalized * _travel : Vector2.zero;
            _family.transform.localPosition = Phase11Helper.ToUnity(familyPos.x, familyPos.y);
            if (_travel < targetLen) return;
            _family.SetActive(false);
            if (Mission.Progress.Complete("rescue:" + Id))
                Mission.ShowDialogue(WildfireText.Get("WF_GROUP_SAFE", "Civilian group evacuated. Shelter route secured."), 5f);
            Redraw();
            _instructions.text = StatusText;
        }

        private void Redraw() => _canvasItem?.QueueRedraw();

        private void DrawCanvas(AxCanvas _canvas)
        {
            CanvasColor lineC = Phase11Helper.Hex(RouteSecured ? "#77efff" : "#77868f");
            _canvas.DrawLine(-60f, 2f, ShelterOffset.x + 60f, ShelterOffset.y + 2f, lineC, 4f);
            CanvasColor dotC = Phase11Helper.Hex(Evacuated ? "#77ffba" : "#ffcf8a");
            _canvas.DrawCircle(ShelterOffset.x, ShelterOffset.y - 160f, 11f, dotC);
        }
    }
}
