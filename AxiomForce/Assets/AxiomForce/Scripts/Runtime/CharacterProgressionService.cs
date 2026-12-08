using System;
using System.Text.Json;
using UnityEngine;
using static CharacterProgressionManager;

namespace AxiomForce
{
    /// <summary>Owns the runtime operative progression and its original-compatible account document.</summary>
    public sealed class CharacterProgressionService : MonoBehaviour
    {
        private SaveDataModel _data = new();
        private SessionManager? _sessions;
        private bool _storageLoaded;
        private long _loadedGeneration;

        /// <summary>The component registered after the UI sound manager.</summary>
        public static CharacterProgressionService? Instance { get; private set; }

        /// <summary>Registers this component before wiring its account subscription.</summary>
        public void Initialize() => Instance = this;

        /// <summary>Loads progression for the current account, and refreshes on sign-in or sign-out.</summary>
        public void Connect(SessionManager sessions)
        {
            if (_sessions != null) _sessions.AccountLoaded -= OnAccountLoaded;
            _sessions = sessions;
            _sessions.AccountLoaded += OnAccountLoaded;
            LoadProgression();
        }

        /// <summary>Refreshes runtime state whenever the account cache changes identity or readiness.</summary>
        private void OnAccountLoaded(bool _) => LoadProgression();

        /// <summary>
        /// Retrieves the progression data for an operative. Automatically creates default if missing.
        /// </summary>
        public HeroProgressionData GetOperativeData(string operativeName)
        {
            if (operativeName == "Phoenicia") operativeName = "Aura Phoenicia";
            if (!_data.Operatives.TryGetValue(operativeName, out var heroData))
            {
                heroData = new HeroProgressionData
                {
                    Level = 1,
                    CurrentSparks = 0,
                    SkillPoints = 0,
                    UpgradeRanks = new int[3]
                };
                _data.Operatives[operativeName] = heroData;
            }
            return heroData;
        }

        /// <summary>The account-wide sparks reserve. Changes are queued for the signed-in account.</summary>
        public int GlobalSparksBank
        {
            get => _data.GlobalSparksBank;
            set
            {
                _data.GlobalSparksBank = Math.Max(0, value);
                SaveProgression();
            }
        }

        /// <summary>
        /// Adds sparks to an operative's level-up meter.
        /// </summary>
        public void AddSparks(string operativeName, int amount)
        {
            if (amount <= 0) return;
            var hero = GetOperativeData(operativeName);
            hero.CurrentSparks += amount;
            _data.GlobalSparksBank += amount;
            SaveProgression();
        }

        /// <summary>
        /// Returns true if the operative has enough sparks to level up.
        /// </summary>
        public bool CanLevelUp(string operativeName)
        {
            var hero = GetOperativeData(operativeName);
            if (hero.Level >= MaxLevel) return false;
            int needed = GetRequiredSparksForLevel(hero.Level);
            return hero.CurrentSparks >= needed;
        }

        /// <summary>
        /// Levels up the operative, deducting the required sparks and awarding 1 Skill Point.
        /// </summary>
        public bool LevelUp(string operativeName)
        {
            if (!CanLevelUp(operativeName)) return false;

            var hero = GetOperativeData(operativeName);
            int needed = GetRequiredSparksForLevel(hero.Level);
            hero.CurrentSparks -= needed;
            hero.Level += 1;
            hero.SkillPoints += 1;
            SaveProgression();
            return true;
        }

        /// <summary>
        /// Purchases an upgrade tier for the given track index (0, 1, or 2) using 1 Skill Point.
        /// </summary>
        public bool PurchaseUpgrade(string operativeName, int trackIndex)
        {
            if (trackIndex < 0 || trackIndex >= 3) return false;

            var hero = GetOperativeData(operativeName);
            if (hero.SkillPoints <= 0) return false;
            if (hero.UpgradeRanks[trackIndex] >= MaxUpgradeRank) return false;

            hero.SkillPoints -= 1;
            hero.UpgradeRanks[trackIndex] += 1;
            SaveProgression();
            return true;
        }

        /// <summary>
        /// Resets all purchased upgrades for an operative and refunds all spent skill points.
        /// </summary>
        public void RespecUpgrades(string operativeName)
        {
            var hero = GetOperativeData(operativeName);
            int refunded = 0;
            for (int i = 0; i < 3; i++)
            {
                refunded += hero.UpgradeRanks[i];
                hero.UpgradeRanks[i] = 0;
            }
            hero.SkillPoints += refunded;
            SaveProgression();
        }

        /// <summary>
        /// Computes the effective gameplay modifiers for a character based on level and upgrade ranks.
        /// </summary>
        public (float healthBonusPct, float speedBonusPct, float damageBonusPct, float cooldownReductionPct) GetEffectiveModifiers(string operativeName)
        {
            var hero = GetOperativeData(operativeName);

            // Baseline level scaling: +3% health, +1.5% speed, +2.5% damage per level above 1
            int bonusLevels = Math.Max(0, hero.Level - 1);
            float healthPct = bonusLevels * 0.03f;
            float speedPct = bonusLevels * 0.015f;
            float dmgPct = bonusLevels * 0.025f;
            float cdrPct = 0f;

            var defs = GetUpgradeDefs(operativeName);
            for (int i = 0; i < 3 && i < defs.Length; i++)
            {
                int rank = hero.UpgradeRanks[i];
                if (rank <= 0) continue;

                float trackBonus = rank * defs[i].StatBonusPerRank;
                if (defs[i].StatLabel.Contains("DMG") || defs[i].StatLabel.Contains("Damage"))
                {
                    dmgPct += trackBonus;
                }
                else if (defs[i].StatLabel.Contains("Cooldown"))
                {
                    cdrPct += trackBonus;
                }
                else if (defs[i].StatLabel.Contains("Speed"))
                {
                    speedPct += trackBonus;
                }
                else if (defs[i].StatLabel.Contains("HP") || defs[i].StatLabel.Contains("Shield") || defs[i].StatLabel.Contains("Resistance"))
                {
                    healthPct += trackBonus;
                }
                else
                {
                    dmgPct += trackBonus * 0.5f;
                }
            }

            return (healthPct, speedPct, dmgPct, Math.Min(0.50f, cdrPct));
        }

        /// <summary>Queues the account document only after progression for this account loaded successfully.</summary>
        public void SaveProgression()
        {
            if (!_storageLoaded || _sessions == null || _loadedGeneration != _sessions.AccountGeneration) return;
            if (!_sessions.WriteStateJson(StorageKey, JsonSerializer.Serialize(_data)))
                Debug.LogWarning("Progression was not saved: no account is signed in.");
        }

        /// <summary>Loads the legacy save model and disables writing if the stored document is invalid.</summary>
        public void LoadProgression()
        {
            _data = new SaveDataModel();
            _storageLoaded = false;
            if (_sessions == null || !_sessions.AccountReady) return;
            try
            {
                string? json = AccountDocs.Get(StorageKey);
                var data = json == null ? new SaveDataModel() : JsonSerializer.Deserialize<SaveDataModel>(json);
                if (data?.Operatives == null) throw new JsonException();
                foreach (var hero in data.Operatives.Values)
                    if (hero?.UpgradeRanks == null || hero.UpgradeRanks.Length != 3)
                        throw new JsonException();
                _data = data;
                _loadedGeneration = _sessions.AccountGeneration;
                _storageLoaded = true;
            }
            catch (JsonException)
            {
                // A damaged account's data must not overwrite its stored document or show a previous account's state.
                Debug.LogWarning("Account progression could not be read.");
            }
        }

        /// <summary>Unwires account events and releases the static reference.</summary>
        private void OnDestroy()
        {
            if (_sessions != null) _sessions.AccountLoaded -= OnAccountLoaded;
            if (Instance == this) Instance = null;
        }
    }
}

