#nullable enable
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static AxiomForce.FrontEndSelectors;
using static CharacterProgressionManager;

namespace AxiomForce
{
    /// <summary>Binds the operative augmentation modal to the account progression service and authored track cards.</summary>
    internal sealed class FrontEndUpgrades
    {
        private const string Top = "MainVBox/TopCard/VBox/";
        private const string Actions = Top + "ActionRow/";
        private const string Tracks = "MainVBox/TracksContainer/";
        private const string Stats = "MainVBox/StatsPanel/HBox/";
        private readonly Transform _root;
        private readonly Action _changed;
        private readonly Button _back;
        private readonly Button _levelUp;
        private readonly Button _harvest;
        private readonly Button _respec;
        private readonly Button[] _trackButtons = new Button[3];

        /// <summary>The first track's Upgrade button, which the original focuses even while it is disabled.</summary>
        internal Selectable FirstTrack => _trackButtons[0];
        private readonly Slider _progress;
        private string _operative = OperativeRoster.Starter;

        /// <summary>Connects augmentation operations once, retaining the supplied close and refresh callbacks.</summary>
        internal FrontEndUpgrades(Transform root, Action close, Action changed)
        {
            _root = root;
            _changed = changed;
            _back = Button(root, "Header/BackBtn");
            _levelUp = Button(root, Actions + "LevelUpBtn");
            _harvest = Button(root, Actions + "HarvestSparksBtn");
            _respec = Button(root, Actions + "RespecBtn");
            _back.onClick.AddListener(() => close());
            _levelUp.onClick.AddListener(() => Change(service => service.LevelUp(_operative), true));
            _harvest.onClick.AddListener(() => Change(service =>
            {
                service.AddSparks(_operative, 100);
                return true;
            }));
            _respec.onClick.AddListener(() => Change(service =>
            {
                service.RespecUpgrades(_operative);
                return true;
            }, true));

            for (int i = 0; i < _trackButtons.Length; i++)
            {
                int track = i;
                _trackButtons[i] = Button(root, Track(i) + "UpgradeBtn");
                _trackButtons[i].onClick.AddListener(() => Change(service => service.PurchaseUpgrade(_operative, track)));
            }

            _progress = root.Find(Top + "SparksBox/SparksProgressBar").GetComponent<Slider>();
        }

        /// <summary>Refreshes level, sparks, ranks, bonuses and availability with the account's current values.</summary>
        internal Selectable Refresh(string operative)
        {
            _operative = operative;
            var service = CharacterProgressionService.Instance;
            var hero = service != null ? service.GetOperativeData(operative) : new HeroProgressionData();
            var definitions = GetUpgradeDefs(operative);
            bool canWrite = service != null && SessionManager.Instance != null && SessionManager.Instance.AccountReady;
            bool maxLevel = hero.Level >= MaxLevel;
            int need = GetRequiredSparksForLevel(hero.Level);
            bool canLevel = canWrite && service!.CanLevelUp(operative);

            Set(Top + "OperativeName", Text(operative).ToUpperInvariant());
            Set(Top + "OperativeClass", $"// {Text("LEVEL")} {hero.Level} {Text("AUGMENTATION PROFILE")}");
            Set(Top + "LevelRow/LevelBadge", maxLevel ? "LVL 10 [MAX]" : $"LVL {hero.Level:D2}");
            Set(Top + "SparksBox/SparksProgressLabel",
                maxLevel ? Text("⚡ MAXIMUM AUGMENTATION ACHIEVED") : $"⚡ {hero.CurrentSparks} / {need} {Text("SPARKS")}");
            _progress.maxValue = maxLevel ? 1 : need;
            _progress.SetValueWithoutNotify(maxLevel ? 1 : hero.CurrentSparks);

            _levelUp.interactable = canLevel;
            _harvest.interactable = _respec.interactable = canWrite;
            Caption(_levelUp, maxLevel ? Text("MAX LEVEL") :
                $"{(canLevel ? "⚡ " : "")}{Text("LEVEL UP")} ({need} {Text("SPARKS")})");
            Set(Actions + "SkillPointsLabel", $"{Text("SKILL POINTS")}: {hero.SkillPoints}",
                hero.SkillPoints > 0 ? new Color(1, .85f, .2f) : new Color(.6f, .6f, .7f));
            Set("Header/BankSparksLabel", $"⚡ {Text("BANK")}: {(service != null ? service.GlobalSparksBank : 0)} {Text("SPARKS")}");

            var stats = service != null ? service.GetEffectiveModifiers(operative) : default;
            Set(Stats + "HealthBox/Value", $"+{stats.healthBonusPct * 100:F0}% HP");
            Set(Stats + "SpeedBox/Value", $"+{stats.speedBonusPct * 100:F1}% SPD");
            Set(Stats + "DamageBox/Value", $"+{stats.damageBonusPct * 100:F0}% ATK");
            Set(Stats + "CdrBox/Value", $"-{stats.cooldownReductionPct * 100:F0}% CDR");

            for (int track = 0; track < definitions.Length; track++)
            {
                var definition = definitions[track];
                int rank = Mathf.Clamp(hero.UpgradeRanks[track], 0, MaxUpgradeRank);
                bool maxRank = rank >= MaxUpgradeRank;
                string path = Track(track);
                Set(path + "HeaderRow/Name", $"{definition.Icon} {Text(definition.Name)}");
                string pips = string.Join(" ", Enumerable.Range(1, MaxUpgradeRank).Select(pip => pip <= rank ? "■" : "□"));
                Set(path + "HeaderRow/Rank", $"[ {pips} ]  {Text("RANK")} {rank}/{MaxUpgradeRank}",
                    maxRank ? new Color(1, .84f, .2f) : new Color(0, .94f, 1));
                Set(path + "Desc", Text(rank > 0 && rank < definition.RankDescriptions.Length
                    ? definition.RankDescriptions[rank] : definition.Tagline));
                string next = rank + 1 < definition.RankDescriptions.Length
                    ? definition.RankDescriptions[rank + 1] : $"+{definition.StatBonusPerRank * 100:F0}% {Text(definition.StatLabel)}";
                Set(path + "NextRankPreview", maxRank ? Text("✔ MAXIMUM AUGMENTATION RANK REACHED") : $"{Text("NEXT")}: {Text(next)}",
                    maxRank ? new Color(.2f, .9f, .5f) : new Color(1, .75f, .2f));
                _trackButtons[track].interactable = canWrite && hero.SkillPoints > 0 && !maxRank;
                Caption(_trackButtons[track], Text(maxRank ? "MAXED" : "UPGRADE [ 1 SP ]"));
            }
            // OperativeUpgradeScreen.OpenForOperative: Level Up when it is enabled, otherwise the first track button,
            // even while disabled (callers register it with FrontEndScreen.AllowDisabledFocus).
            return _levelUp.interactable ? _levelUp : _trackButtons[0];
        }

        /// <summary>Executes a permitted account mutation and repairs focus when the selected purchase becomes disabled.</summary>
        private void Change(Func<CharacterProgressionService, bool> operation, bool transition = false)
        {
            if (SessionManager.Instance == null || !SessionManager.Instance.AccountReady ||
                CharacterProgressionService.Instance is not { } service || !operation(service)) return;
            if (transition) UISoundManager.Instance?.PlayTransitionSound();
            else UISoundManager.Instance?.PlayClickSound();
            var focus = Refresh(_operative);
            var input = EventSystem.current;
            if (input != null && input.currentSelectedGameObject != null &&
                input.currentSelectedGameObject.TryGetComponent<Selectable>(out var selected) && !selected.IsInteractable())
                input.SetSelectedGameObject(focus.gameObject);
            _changed();
        }

        /// <summary>Finds the authored path for an individual augmentation track.</summary>
        private static string Track(int index) => $"{Tracks}TrackCard_{index}/VBox/";

        /// <summary>Updates an authored augmentation label and its optional state colour.</summary>
        private void Set(string path, string value, Color? colour = null)
        {
            var label = Label(_root, path);
            label.text = value;
            if (colour.HasValue) label.color = colour.Value;
        }
    }
}
