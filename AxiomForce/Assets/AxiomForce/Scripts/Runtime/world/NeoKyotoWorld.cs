#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>
    /// Streamed Neo-Los Angeles exploration scene (keeps class name <c>NeoKyotoWorld</c> for save compatibility).
    /// Handles 48-minute weather cycles, chunk streaming, playable Little Tokyo &amp; Concrete Wards quests,
    /// map/conversation overlays, and account save persistence.
    /// </summary>
    public sealed class NeoKyotoWorld : MonoBehaviour
    {
        public enum AlertState { None, Suspicion, Search, Pursuit }
        public enum WeatherState { Clear, Rain, Fog, RegionalStorm }

        public static WeatherState GetWeatherForTime(double worldMinutes)
        {
            double cycle = (worldMinutes % 48.0 + 48.0) % 48.0;
            return cycle switch
            {
                < 24.0 => WeatherState.Clear,
                < 32.0 => WeatherState.Rain,
                < 40.0 => WeatherState.Fog,
                _ => WeatherState.RegionalStorm
            };
        }

        public WeatherState CurrentWeather => GetWeatherForTime(_worldTimeMinutes);
        public WorldDefinition Definition => _world;
        public WorldSave State => _state;
        public int Progress => _progress;
        public WorldPoint PositionMetres => _positionMetres;
        public bool MapOpen => _mapPanel != null && _mapPanel.activeSelf;

        private WorldDefinition _world = WorldCatalog.Definition;
        private readonly WorldStream _stream = new();
        private readonly Dictionary<ChunkAddress, WorldChunkView> _views = new();
        private WorldSave _state = WorldSave.AfterMission(1);
        private WorldPoint _positionMetres = new(64000, 64000);
        private ChunkAddress _origin;
        private int _progress = 1;
        private double _worldTimeMinutes;

        private ExplorationPlayer _player = null!;
        private WorldEncounterController _encounters = null!;
        private WorldConversationPanel _conversation = null!;
        private WorldMap _miniMap = null!;
        private WorldMap _fullMap = null!;
        private GameObject? _mapPanel;
        private TMP_Text? _statusLabel, _headingLabel, _questLabel;
        private bool _initialized;

        private void Awake()
        {
            EnsureInitialized();
        }

        public void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            _progress = Math.Max(1, Global.Instance?.UnlockedLevels ?? 1);
            _state = WorldSave.AfterMission(_progress);
            _positionMetres = _state.Position;
            _origin = new ChunkAddress((int)Math.Floor(_positionMetres.X / 128.0), (int)Math.Floor(_positionMetres.Y / 128.0), _positionMetres.Layer);

            var playerGo = new GameObject("ExplorationPlayer");
            playerGo.transform.SetParent(transform, false);
            _player = playerGo.AddComponent<ExplorationPlayer>();
            _player.City = _world;
            _player.MovementEnabled = true;

            // Godot's player node carries a Camera2D at (0, -40) with zoom 0.8 and no smoothing. Without a Unity camera
            // linked to the viewport the world drew nothing but an unscaled blank field.
            GameplayCamera.EnsureFor(transform, glow: false);   // no WorldEnvironment in the Godot world scene
            var camGo = new GameObject("Camera2D");
            camGo.transform.SetParent(playerGo.transform, false);
            camGo.transform.localPosition = AxiomForce.Parity.GodotSpace.ToUnity(new Vector2(0f, -40f));
            var cam = camGo.AddComponent<GodotCamera2D>();
            cam.Zoom = new Vector2(0.8f, 0.8f);
            cam.PositionSmoothingEnabled = false;
            cam.Enabled = true;

            var encGo = new GameObject("WorldEncounters");
            encGo.transform.SetParent(transform, false);
            _encounters = encGo.AddComponent<WorldEncounterController>();

            // Godot's Place(): the player stands at the saved position measured from the origin chunk's corner.
            _player.Position = ExplorationPlayer.Project(_positionMetres.X - _origin.X * 128, _positionMetres.Y - _origin.Y * 128);

            BuildHud();
            SyncChunks();
        }

        private void BuildHud()
        {
            var hudGo = new GameObject("WorldHud");
            hudGo.transform.SetParent(transform, false);
            var canvas = hudGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 4000;
            var scaler = hudGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            hudGo.AddComponent<GraphicRaycaster>();

            var headerGo = new GameObject("Heading");
            headerGo.transform.SetParent(hudGo.transform, false);
            var hRect = headerGo.AddComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0f, 1f);
            hRect.anchorMax = new Vector2(0f, 1f);
            hRect.offsetMin = new Vector2(24f, -72f);
            hRect.offsetMax = new Vector2(620f, -24f);
            _headingLabel = headerGo.AddComponent<TextMeshProUGUI>();
            _headingLabel.fontSize = 22f;
            _headingLabel.color = Color.white;

            var statusGo = new GameObject("Status");
            statusGo.transform.SetParent(hudGo.transform, false);
            var sRect = statusGo.AddComponent<RectTransform>();
            sRect.anchorMin = new Vector2(0f, 1f);
            sRect.anchorMax = new Vector2(0f, 1f);
            sRect.offsetMin = new Vector2(24f, -110f);
            sRect.offsetMax = new Vector2(620f, -72f);
            _statusLabel = statusGo.AddComponent<TextMeshProUGUI>();
            _statusLabel.fontSize = 16f;
            _statusLabel.color = new Color(0.75f, 0.92f, 1f, 1f);

            var questGo = new GameObject("Quest");
            questGo.transform.SetParent(hudGo.transform, false);
            var qRect = questGo.AddComponent<RectTransform>();
            qRect.anchorMin = new Vector2(0f, 1f);
            qRect.anchorMax = new Vector2(0f, 1f);
            qRect.offsetMin = new Vector2(24f, -150f);
            qRect.offsetMax = new Vector2(620f, -110f);
            _questLabel = questGo.AddComponent<TextMeshProUGUI>();
            _questLabel.fontSize = 16f;
            _questLabel.color = new Color(1f, 0.92f, 0.55f, 1f);

            // Godot anchors the minimap to the top right of the HUD layer: 260 x 180 pixels, 24 from the top and right edges.
            // A screen-space canvas layer keeps it fixed on screen while the camera follows the player.
            var miniLayerGo = new GameObject("MiniMapLayer");
            miniLayerGo.transform.SetParent(transform, false);
            miniLayerGo.AddComponent<GodotCanvasLayer>().Layer = 1;
            var miniGo = new GameObject("MiniMap");
            miniGo.transform.SetParent(miniLayerGo.transform, false);
            _miniMap = miniGo.AddComponent<WorldMap>();
            _miniMap.World = this;
            _miniMap.Mini = true;
            _miniMap.Size = new Vector2(260f, 180f);
            miniGo.transform.localPosition = AxiomForce.Parity.GodotSpace.ToUnity(new Vector2(1920f - 284f, 24f));

            _mapPanel = new GameObject("MapPanel");
            _mapPanel.transform.SetParent(hudGo.transform, false);
            var mapGo = new GameObject("FullMap");
            mapGo.transform.SetParent(_mapPanel.transform, false);
            _fullMap = mapGo.AddComponent<WorldMap>();
            _fullMap.World = this;
            _fullMap.Mini = false;
            _fullMap.Size = new Vector2(900f, 900f);
            _mapPanel.SetActive(false);

            var convGo = new GameObject("WorldConversationPanel");
            convGo.transform.SetParent(hudGo.transform, false);
            _conversation = convGo.AddComponent<WorldConversationPanel>();
            _conversation.EnsureBuilt();
            convGo.SetActive(false);

            RefreshLabels();
        }

        public void SetWaypoint(WorldPoint point)
        {
            _state = _state with { Waypoint = point };
            _miniMap?.QueueRedraw();
            _fullMap?.QueueRedraw();
        }

        public void AdvanceTime(double minutes)
        {
            _worldTimeMinutes += minutes;
        }

        public void SyncChunks()
        {
            var needed = WorldStream.Window(_origin, 1);
            foreach (var addr in needed)
            {
                if (_views.ContainsKey(addr)) continue;
                var data = WorldGeneration.Generate(_world, addr);
                var go = new GameObject($"Chunk_{addr.X}_{addr.Y}_{addr.Layer}");
                go.transform.SetParent(transform, false);
                Vector2 chunkPx = ExplorationPlayer.Project((addr.X - _origin.X) * 128, (addr.Y - _origin.Y) * 128);
                go.transform.localPosition = AxiomForce.Parity.GodotSpace.ToUnity(chunkPx);
                var view = go.AddComponent<WorldChunkView>();
                view.Initialize(data, _world);
                _views[addr] = view;
            }
        }

        public async Task SaveWorldAsync()
        {
            int session = SessionManager.Instance?.CurrentSessionId ?? -1;
            if (session <= 0) return;
            _state = _state with { Position = _positionMetres };
            await WorldStorage.SaveAsync(session, _state);
        }

        private void RefreshLabels()
        {
            var region = _world.Region(_positionMetres);
            if (_headingLabel != null) _headingLabel.text = WorldText.Get(region.Name);
            if (_statusLabel != null) _statusLabel.text = $"{WorldText.Get("Weather")}: {CurrentWeather}";
            string? activeQuest = _state.ActiveQuests?.Keys.FirstOrDefault();
            if (_questLabel != null) _questLabel.text = WorldText.Get(activeQuest ?? "Explore Neo-Los Angeles");
        }

        private void Update()
        {
            if (!_initialized) return;
            _worldTimeMinutes += Time.deltaTime / 60.0;
            _encounters.Tick(Time.deltaTime, _positionMetres, _origin, dmg => _player.TakeDamage(dmg));
            RefreshLabels();
        }
    }
}
