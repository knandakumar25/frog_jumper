#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static AxiomForce.FrontEndSelectors;

namespace AxiomForce
{
    /// <summary>Shows roster ownership and the read-only operative dossier, with explicit actions for selection and augmentation.</summary>
    public sealed class FrontEndRoster : MonoBehaviour
    {
        private const string Roster = "MainLayout/LeftListPanel/VBox/";
        private const string Showcase = "MainLayout/RightShowcasePanel/VBox/";
        private const string Abilities = Showcase + "AbilitiesBox/";
        private const string Details = Abilities + "AbilityDescPanel/DescVBox/";

        private static readonly string[] Moves = { "Idle", "Walk", "Run", "Jump", "Double jump", "Katana", "Martial strike" };
        private static readonly string[] AbilityButtons = { "PrimaryAbilityBtn", "SecondaryAbilityBtn", "DashAbilityBtn", "SlamAbilityBtn" };
        private static readonly string[] AbilityIcons = { "⚡", "🛡️", "💨", "💥" };
        private static readonly string[] AbilityKinds = { "PRIMARY", "SECONDARY", "MOBILITY", "SLAM" };
        private FrontEndScreen _screen = null!;
        private Transform _layout = null!, _upgradePanel = null!;
        private FrontEndUpgrades _upgradeView = null!;
        private FrontEndOperativePreview _preview = null!;
        private TMP_Text _previewStatus = null!;
        private Button _upgrade = null!, _deploy = null!;
        private readonly Button[] _rosterButtons = new Button[6], _abilityButtons = new Button[4], _motionButtons = new Button[7];
        private readonly CanvasGroup[] _rosterTints = new CanvasGroup[6];
        private Dossier _selected = Dossiers[0];
        private OperativeRoster _roster = OperativeRoster.ForLevelStart(1);
        private Segments _speed = null!, _agility = null!;
        private int _abilitySlot, _movementSlot;
        private bool _upgradeOpen;

        /// <summary>Wires authored selectors, constructs the reference's dynamic art study and establishes initial focus.</summary>
        internal void Bind(FrontEndScreen screen, int? fixtureProgress = null, string? fixtureOperative = null)
        {
            _screen = screen;
            _layout = transform.Find("MainLayout");
            _upgradePanel = transform.Find("OperativeUpgradeScreen");
            _upgradePanel.gameObject.SetActive(false);
            _upgrade = Button(transform, Showcase + "Footer/UpgradeOperativeBtn");
            _deploy = Button(transform, Showcase + "Footer/DeployButton");
            _upgradeView = new FrontEndUpgrades(_upgradePanel, CloseUpgrade, RefreshSelection);
            _upgrade.onClick.AddListener(OpenUpgrade);
            _deploy.onClick.AddListener(Deploy);
            screen.Back = Back;

            _speed = new Segments(transform.Find(Showcase + "StatsBox/SpeedMeter"));
            _agility = new Segments(transform.Find(Showcase + "StatsBox/AgilityMeter"));
            for (int i = 0; i < Dossiers.Length; i++)
            {
                Dossier dossier = Dossiers[i];
                Button button = Button(transform, Roster + "CharacterGrid/" + dossier.Node);
                _rosterButtons[i] = button;
                _rosterTints[i] = button.gameObject.AddComponent<CanvasGroup>();
                button.onClick.AddListener(() => SelectOperative(dossier.Name));
                var trigger = button.gameObject.AddComponent<EventTrigger>();
                var entry = new EventTrigger.Entry { eventID = EventTriggerType.Select };
                entry.callback.AddListener(_ => SelectOperative(dossier.Name));
                trigger.triggers.Add(entry);
            }
            for (int i = 0; i < AbilityButtons.Length; i++)
            {
                int index = i;
                var button = Button(transform, Abilities + "AbilityButtonsGrid/" + AbilityButtons[i]);
                _abilityButtons[i] = button;
                button.onClick.AddListener(() => PreviewAbility(index));
            }
            BuildStudy();
            var backdrop = transform.Find("AnimatedBackdrop");
            if (backdrop != null) FrontEndBackdrop.Bind(backdrop, true);
            _roster = OperativeRoster.ForLevelStart(fixtureProgress ?? Global.Instance?.UnlockedLevels ?? 1);
            SelectOperative(fixtureOperative ?? Global.Instance?.SelectedCharacter ?? OperativeRoster.Starter);
            if (LocaleService.Instance != null) LocaleService.Instance.LanguageChanged += OnLanguageChanged;
            if (SessionManager.Instance != null) SessionManager.Instance.AccountLoaded += AccountChanged;
            UISoundManager.AutoWireButtons(transform);
            _screen.Focus(_rosterButtons[0]);
        }

        /// <summary>Updates the highlighted dossier without fielding the character or touching the save.</summary>
        public void SelectOperative(string operative)
        {
            string name = OperativeRoster.Normalize(operative);
            _selected = Array.Find(Dossiers, dossier => dossier.Name == name) ?? Dossiers[0];
            _abilitySlot = _movementSlot = -1;
            _preview.Select(_selected.Id);
            RefreshSelection();
        }

        /// <summary>Plays the selected slot without changing account state.</summary>
        private void PreviewAbility(int slot)
        {
            _abilitySlot = slot;
            _movementSlot = -1;
            _preview.Play(_selected.Abilities[slot].Name, slot);
            AbilityDetails();
        }

        /// <summary>Auditions one of the reference action study's movement controls.</summary>
        private void PreviewMove(int index)
        {
            _movementSlot = index;
            _abilitySlot = -1;
            _preview.Play(Moves[index]);
            AbilityDetails();
        }

        /// <summary>Refreshes the dossier without restarting the current motion when the language changes.</summary>
        private void OnLanguageChanged(string _)
        {
            RefreshSelection();
            if (_upgradeOpen) _upgradeView.Refresh(_selected.Name);
        }

        /// <summary>Rebuilds the progress-derived roster whenever the account cache changes.</summary>
        private void AccountChanged(bool _)
        {
            _roster = OperativeRoster.ForLevelStart(Global.Instance?.UnlockedLevels ?? 1);
            RefreshSelection();
            if (_upgradeOpen) _upgradeView.Refresh(_selected.Name);
        }

        /// <summary>Releases account and language subscriptions with the screen.</summary>
        private void OnDestroy()
        {
            if (LocaleService.Instance != null) LocaleService.Instance.LanguageChanged -= OnLanguageChanged;
            if (SessionManager.Instance != null) SessionManager.Instance.AccountLoaded -= AccountChanged;
        }

        /// <summary>Displays the selected dossier, progression-adjusted stats and each roster button's story gating.</summary>
        private void RefreshSelection()
        {
            Set("Header", Text("SQUAD ROSTER"));
            Set(Abilities + "AbilitiesHeader", Text("OPERATIVE TACTICAL LOADOUT"));
            Set(Roster + "ListTitle", $"{Text("OPERATIVES")}  {_roster.Unlocked.Count}/{Dossiers.Length} {Text("UNLOCKED")}");
            Set(Showcase + "SelectedName", Upper(_selected.Name));
            Set(Showcase + "CivilianName", $"{Text("IDENTITY")}: {Upper(_selected.Civilian)}");
            Set(Showcase + "ClassTag", $"// {Text("CLASS")}: {Upper(_selected.Class)}");
            var service = CharacterProgressionService.Instance;
            float bonus = service != null ? service.GetEffectiveModifiers(_selected.Name).speedBonusPct : 0;
            _speed.Set(Text("SPEED"), Mathf.Clamp(_selected.Speed * (1 + bonus), 0, 100));
            _agility.Set(Text("AGILITY"), Mathf.Clamp(_selected.Agility * (1 + bonus * .5f), 0, 100));

            for (int i = 0; i < Dossiers.Length; i++)
            {
                var operative = Dossiers[i];
                bool owned = _roster.IsUnlocked(operative.Name);
                Caption(_rosterButtons[i], $"{Text(operative.Name)} [{Text(operative.Civilian)}]{(owned ? "" : $"  {Text("LOCKED")}")}");
                // Godot: button.Modulate = (.6, .6, .7, .85) when locked. Modulate multiplies the button and its
                // children, so the alpha goes on the CanvasGroup and the color on every renderer's own tint, which
                // uGUI multiplies with the vertex colors (the buttons use no color transition that would reset it).
                _rosterTints[i].alpha = owned ? 1 : .85f;
                var tint = owned ? Color.white : new Color(.6f, .6f, .7f, 1f);
                foreach (var graphic in _rosterButtons[i].GetComponentsInChildren<Graphic>(true))
                    graphic.canvasRenderer.SetColor(tint);
            }
            bool available = _roster.IsAvailable(_selected.Name);
            _deploy.interactable = available && SessionManager.Instance != null && SessionManager.Instance.AccountReady;
            Caption(_deploy, available ? Text("SET ACTIVE") : _roster.IsUnlocked(_selected.Name)
                ? Text(_roster.AvailabilityReason(_selected.Name)) : $"{Text("LOCKED")} - {Text("JOINS IN MISSION")} {JoinMission(_selected.Name)}");
            int level = service != null ? service.GetOperativeData(_selected.Name).Level : 1;
            Caption(_upgrade, $"⚡ {Text("UPGRADE OPERATIVE")} [LVL {level}]{(service != null && service.CanLevelUp(_selected.Name) ? " (!)" : "")}");
            for (int i = 0; i < _abilityButtons.Length; i++)
                Caption(_abilityButtons[i], $"{AbilityIcons[i]} {Upper(_selected.Abilities[i].Name)}");
            for (int i = 0; i < _motionButtons.Length; i++)
            {
                Caption(_motionButtons[i], Text(Moves[i]));
                _motionButtons[i].gameObject.SetActive(i < 5 || _selected.Id == "cyber_shogun");
            }
            AbilityDetails();
            WireFocus();
        }

        /// <summary>Shows the selected ability's authored data and keeps its content synchronized with the preview action.</summary>
        private void AbilityDetails()
        {
            int slot = Mathf.Max(0, _abilitySlot);
            var ability = _selected.Abilities[slot];
            string damage = ability.Damage > 0 ? $"{Text("DMG")}: {ability.Damage:F0}" : Text("TACTICAL");
            Set(Details + "AbilityBadgeLabel", $"[{Text(AbilityKinds[slot])}] {Upper(ability.Name)} • {Text("CD")}: {ability.Cooldown:F1}s • {damage}");
            Set(Details + "AbilityDescLabel", Text(ability.Description));
            var status = Label(transform, Details + "AbilityStatusLabel");
            status.text = _abilitySlot >= 0 ? $"▶ {Text("PREVIEWING")}: {Upper(ability.Name)}..." : Text("✔ READY // SELECT ABILITY TO PREVIEW");
            status.color = _abilitySlot >= 0 ? new Color(0, .94f, 1) : new Color(.2f, 1, .5f, .9f);
            string action = _movementSlot < 0 ? "Idle" : Moves[_movementSlot];
            _previewStatus.text = _abilitySlot >= 0 ? $"{Text(ability.Name)} • {Text("visual ability preview")}"
                : $"{Text(action)} • {Text("character preview")}";
        }

        /// <summary>Hides the dossier and opens the nested augmentation screen for the highlighted operative.</summary>
        private void OpenUpgrade()
        {
            _upgradeOpen = true;
            _upgradePanel.gameObject.SetActive(true);
            _screen.SetModal(_upgradePanel);
            _layout.gameObject.SetActive(false);
            _screen.AllowDisabledFocus(_upgradeView.FirstTrack);
            _screen.Focus(_upgradeView.Refresh(_selected.Name));
        }

        /// <summary>Closes the augmentation modal and returns focus to its originating button.</summary>
        private void CloseUpgrade()
        {
            UISoundManager.Instance?.PlayClickSound();
            _upgradeOpen = false;
            _layout.gameObject.SetActive(true);
            _upgradePanel.gameObject.SetActive(false);
            _screen.DismissModal();
            _screen.Focus(_upgrade);
        }

        /// <summary>Dismisses the topmost view without changing the active operative.</summary>
        private void Back()
        {
            if (_upgradeOpen) CloseUpgrade();
            else Return(_screen);
        }

        /// <summary>Fields a story-available operative through the shared campaign roster and returns to the menu.</summary>
        private void Deploy()
        {
            if (SessionManager.Instance == null || !SessionManager.Instance.AccountReady || !_roster.IsAvailable(_selected.Name)) return;
            var global = Global.Instance;
            CampaignProgress.PrepareMission(global != null ? global.UnlockedLevels : 1, _selected.Name);
            Return(_screen);
        }

        /// <summary>Builds the reference scene's runtime-created art stage and movement buttons from its existing button style.</summary>
        private void BuildStudy()
        {
            var study = Container(transform.Find(Showcase.TrimEnd('/')), "ShogunArtStudy", GodotControlContainer.Kind.Vertical, 0, 4);
            study.transform.SetSiblingIndex(transform.Find(Abilities.TrimEnd('/')).GetSiblingIndex());
            study.gameObject.AddComponent<GodotControlLayout>().SizeFlags = new Vector2Int(1, 3);
            var stage = new GameObject("ArtPreview", typeof(RectTransform));
            stage.transform.SetParent(study.transform, false);
            var stageLayout = stage.AddComponent<GodotControlLayout>();
            stageLayout.MinimumSize = new Vector2(0, 250);
            stageLayout.SizeFlags = new Vector2Int(1, 3);
            _preview = stage.AddComponent<FrontEndOperativePreview>();
            _preview.Build();
            _previewStatus = MakeLabel(study.transform, "ArtStatus", 16);
            _previewStatus.GetComponent<GodotControlLayout>().Wrap = true;
            var actions = Container(study.transform, "Actions", GodotControlContainer.Kind.Grid, 4, 4);
            actions.Columns = 7;
            for (int i = 0; i < Moves.Length; i++)
            {
                int index = i;
                var button = Instantiate(_abilityButtons[0].gameObject, actions.transform).GetComponent<Button>();
                button.name = Moves[i];
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => PreviewMove(index));
                Caption(button, Text(Moves[i]));
                var caption = button.GetComponentInChildren<TMP_Text>(true);
                // The reference builds these as plain Buttons, so they use the scene theme's font (the one the
                // theme-styled roster buttons show), not the ability buttons' Orbitron override.
                var themed = _rosterButtons[0].GetComponentInChildren<TMP_Text>(true);
                caption.font = themed.font;
                caption.fontSharedMaterial = themed.fontSharedMaterial;
                caption.fontStyle = themed.fontStyle;
                caption.fontSize = 15;
                var layout = button.GetComponent<GodotControlLayout>();
                if (layout == null) layout = button.gameObject.AddComponent<GodotControlLayout>();
                layout.MinimumSize = new Vector2(0, 34);
                layout.SizeFlags = new Vector2Int(3, 1);
                _motionButtons[i] = button;
            }
            var note = MakeLabel(study.transform, "StudyNote", 13);
            note.text = Text("Arrows / D-pad: choose • Enter / A: preview");
            note.GetComponent<GodotControlLayout>().Wrap = true;
        }

        /// <summary>Creates a container using the same Godot layout rules as the authored screen.</summary>
        private static GodotControlContainer Container(Transform parent, string name,
            GodotControlContainer.Kind arrangement, int horizontalGap, int verticalGap)
        {
            var container = new GameObject(name, typeof(RectTransform)).AddComponent<GodotControlContainer>();
            container.transform.SetParent(parent, false);
            container.Arrangement = arrangement;
            container.HorizontalGap = horizontalGap;
            container.VerticalGap = verticalGap;
            return container;
        }

        /// <summary>Uses explicit roster and loadout focus links, skipping controls disabled by the selected operative.</summary>
        private void WireFocus()
        {
            int rosterIndex = Array.IndexOf(Dossiers, _selected);
            Button focusedRoster = _rosterButtons[Mathf.Max(0, rosterIndex)];
            var rows = new List<Button[]>
            {
                _motionButtons.Where(button => button.gameObject.activeSelf).ToArray(),
                _abilityButtons,
                _deploy.interactable ? new[] { _upgrade, _deploy } : new[] { _upgrade }
            };
            for (int i = 0; i < _rosterButtons.Length; i++)
            {
                var button = _rosterButtons[i];
                Links(button, null, rows[0][0],
                    _rosterButtons[(i + _rosterButtons.Length - 1) % _rosterButtons.Length],
                    _rosterButtons[(i + 1) % _rosterButtons.Length]);
            }
            for (int row = 0; row < rows.Count; row++)
            {
                var above = rows[Mathf.Max(0, row - 1)];
                var below = rows[Mathf.Min(rows.Count - 1, row + 1)];
                for (int column = 0; column < rows[row].Length; column++)
                    Links(rows[row][column], column == 0 ? focusedRoster : rows[row][column - 1],
                        rows[row][Mathf.Min(column + 1, rows[row].Length - 1)],
                        above[Mathf.Min(column, above.Length - 1)], below[Mathf.Min(column, below.Length - 1)]);
            }
        }

        /// <summary>Assigns the authored directional navigation graph to a button.</summary>
        private static void Links(Button button, Button? left, Button right, Button up, Button down)
        {
            button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = left,
                selectOnRight = right,
                selectOnUp = up,
                selectOnDown = down
            };
        }

        /// <summary>Reads the mission grant without duplicating the story's unlock table.</summary>
        private static int JoinMission(string name)
        {
            foreach (var mission in LevelCatalog.All)
                if (mission.GrantsOperatives.Contains(name)) return mission.Number;
            return 0;
        }

        /// <summary>Applies English tactical uppercase while leaving translated script casing intact.</summary>
        private static string Upper(string source)
        {
            string translated = Text(source);
            return LocaleService.Instance?.Language.Iso is null or "en" ? translated.ToUpperInvariant() : translated;
        }

        /// <summary>Updates an authored label at the supplied hierarchy path.</summary>
        private void Set(string path, string value) => Label(transform, path).text = value;

        /// <summary>Renders the reference's ten-segment dossier meter and its aligned readout.</summary>
        private sealed class Segments
        {
            private readonly TMP_Text _name, _value;
            private readonly Image[] _pips = new Image[10];

            /// <summary>Builds the meter with the original 4-pixel segment gap and 14-pixel bars.</summary>
            internal Segments(Transform owner)
            {
                // The Godot meter's ready method expands its authored 34-pixel minimum to 42.
                owner.GetComponent<GodotControlLayout>().MinimumSize = new Vector2(0, 42);
                var font = GodotRes.LoadTmpFont("res://assets/fonts/Rajdhani-Bold.ttf");
                _name = MakeLabel(owner, "StatName", 16, TextAlignmentOptions.MidlineLeft);
                _value = MakeLabel(owner, "StatValue", 16, TextAlignmentOptions.MidlineRight);
                if (font != null) _name.font = _value.font = font;
                _name.color = new Color(.85f, .92f, 1, .95f);
                _value.color = new Color(0, .94f, 1);
                TopRect(_name.rectTransform, Vector2.up, Vector2.one, new Vector2(0, -20), Vector2.zero);
                TopRect(_value.rectTransform, Vector2.up, Vector2.one, new Vector2(0, -20), Vector2.zero);

                for (int i = 0; i < _pips.Length; i++)
                {
                    var image = new GameObject($"Segment{i}", typeof(RectTransform)).AddComponent<Image>();
                    image.transform.SetParent(owner, false);
                    image.raycastTarget = false;
                    float left = i / (float)_pips.Length;
                    float right = (i + 1) / (float)_pips.Length;
                    TopRect(image.rectTransform, new Vector2(left, 1), new Vector2(right, 1),
                        new Vector2(4 * left, -36), new Vector2(4 * right - 4, -22));
                    _pips[i] = image;
                }
            }

            /// <summary>Displays the exact stat and rounds the illuminated segments to the nearest tenth.</summary>
            internal void Set(string name, float value)
            {
                // Godot draws the stat name in the current language's font (NotoSans Regular for English) and
                // only the readout in Rajdhani Bold, so the name follows the locale each time the dossier refreshes.
                string localeFont = (LocaleService.Instance?.Language ?? LocaleCatalog.Resolve("en")).Font;
                var nameFont = GodotRes.LoadTmpFont("res://assets/fonts/" + localeFont);
                if (nameFont != null) _name.font = nameFont;
                _name.text = name;
                _value.text = $"{(int)value} / 100";
                int filled = Mathf.FloorToInt(value / 10 + .5f);
                for (int i = 0; i < _pips.Length; i++)
                    _pips[i].color = i < filled ? new Color(0, .94f, 1, .9f) : new Color(.06f, .09f, .2f, .8f);
            }
        }

        /// <summary>Authored display and roster-only stat values from the Godot operative dossier.</summary>
        private sealed record Dossier(string Node, string Id, string Name, string Civilian, string Class, int Speed, int Agility, Ability[] Abilities);

        /// <summary>Display data for one reference tactical loadout slot.</summary>
        private sealed record Ability(string Name, float Cooldown, int Damage, string Description);

        private static readonly Dossier[] Dossiers =
        {
            new("CyberShogun", "cyber_shogun", "Cyber Shogun", "Kaito Kurogane", "Cybernetic Shogun Warrior", 98, 96, new Ability[]
            {
                new("Shogun's Flash", 4, 35, "High-speed katana dash cutting through enemies with nanite plasma edge."),
                new("Kinetic Parry", 5.5f, 20, "Raises dual blade matrix absorbing attacks and counter-blasting shockwaves."),
                new("Cyber Dash", 2.5f, 0, "Directional thruster burst for rapid evasive repositioning."),
                new("Ground Slam", 5, 30, "Downward kinetic drop creating an area shockwave on impact.")
            }),
            new("Oceanus", "oceanus", "Oceanus", "Kiana Vaea", "Hydrokinetic Plasma Manipulator", 96, 97, new Ability[]
            {
                new("Tidal Torrent", 4, 28, "High-pressure hydrokinetic plasma surge propelling hostiles backward."),
                new("Maelstrom Vortex", 6, 20, "Swirling aquatic gravity well pulling enemies toward the center."),
                new("Aqua Jet", 2.5f, 0, "Frictionless hydro-propulsion slide granting rapid evasion."),
                new("Tidal Crash", 5, 30, "Crashing downward drop releasing an expanding shockwave of water pressure.")
            }),
            new("SuryaPrime", "surya_prime", "Surya Prime", "Arjun Varma", "Cosmic Solar Vanguard", 97, 98, new Ability[]
            {
                new("Solar Shield Bash", 4.5f, 35, "Heavy armored charge ramming enemies with reinforced solar bulwark."),
                new("Aegis of the Sun", 5.5f, 15, "Cosmic barrier absorbing incoming fire and shielding the operative."),
                new("Vanguard Dash", 2.5f, 0, "Exoskeleton-assisted burst breaking through enemy formations."),
                new("Cosmic Slam", 5, 35, "Fortress-class seismic stomp destabilizing the ground beneath foes.")
            }),
            new("MirageBlade", "mirage_blade", "Mirage Blade", "Zayd Al-Mansoor", "Crystalline Phantom", 99, 99, new Ability[]
            {
                new("Phase Blink", 3.5f, 25, "Dimensional phase shift instantly blinking behind the target."),
                new("Holographic Decoy", 6, 15, "Deploys a crystalline holographic clone attracting enemy fire before bursting."),
                new("Phase Dash", 2.5f, 0, "Semi-material phase slide slipping through hostile fire unharmed."),
                new("Mirage Drop", 5, 28, "Acrobatic plunge creating a resonating crystalline shockwave.")
            }),
            new("ApexTitan", "apex_titan", "Apex Titan", "King Tariq Nzinga", "Electro-Magnetic Storm Vanguard", 93, 94, new Ability[]
            {
                new("Tectonic Slam", 4.5f, 45, "Shatters the ground with devastating seismic force, launching targets."),
                new("Magnetic Tether", 5.5f, 25, "Electromagnetic pulse dragging distant enemies into crushing range."),
                new("Titan Surge", 2.5f, 0, "Heavy rocket-boosted charge plowing past obstacles."),
                new("Seismic Drop", 5, 40, "Gravitational drop generating destructive radial shockwaves.")
            }),
            new("Phoenicia", "phoenicia", "Aura Phoenicia", "Maya Khoury", "Ultrasonic Prism Weaver", 96, 98, new Ability[]
            {
                new("Harmonic Pulse", 4, 32, "Emits a high-frequency ultrasonic shockwave that staggers targets and deflects incoming energy."),
                new("Prism Reverberation", 5.5f, 22, "Deploys a shimmering prismatic acoustic field dealing resonant periodic damage."),
                new("Wave Glide", 2.5f, 0, "Surges forward on a wave of sound and light for evasive repositioning."),
                new("Cedars' Echo", 5, 32, "Acoustic downward strike sending concentric sonic rings reverberating outward.")
            })
        };
    }
}
