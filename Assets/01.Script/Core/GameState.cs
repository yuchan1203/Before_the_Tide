using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeforeTheTide.Core
{
    public class GameState
    {
        public int CurrentStage { get; set; } = 1;
        public int TideNumber
        {
            get => CurrentStage;
            set => CurrentStage = Mathf.Clamp(value, 1, 10);
        }
        public int HighestUnlockedStage { get; set; } = 1;
        public bool HasCompletedFirstRun { get; set; }
        public double SeaGlass { get; set; }
        public int EverMaxTowerFloor { get; set; }
        public bool EverBuiltLighthouse { get; set; }
        public bool EndingSeen { get; set; }
        public float MusicVolume { get; set; } = 0.7f;
        public float SfxVolume { get; set; } = 0.8f;

        private readonly Dictionary<string, int> _upgradeLevels = new Dictionary<string, int>();

        public event Action OnChanged;

        public bool HasAction(string upgradeId) => GetUpgradeLevel(upgradeId) > 0;
        public bool CanUseHoldDig => HasAction("unlock_hold_dig");
        public bool CanUseDragBuild => HasAction("unlock_drag_build");
        public bool CanUseSweepPickup => HasAction("unlock_sweep");
        public bool IsWaterUnlocked => HasAction("unlock_water_wall");
        public bool AreShellsUnlocked => HasAction("unlock_shells");
        public bool AreHelpersUnlocked => HasAction("unlock_helpers");
        public bool IsEquipmentUnlocked => HasAction("unlock_equipment");
        public bool IsFeverUnlocked => HasAction("unlock_fever");
        public bool IsCallWaveUnlocked => HasAction("unlock_call_wave");
        public bool IsRapidTampUnlocked => HasAction("skill_rapid_tamp");
        public bool IsWaveBreakerUnlocked => HasAction("skill_wave_breaker");

        public int GetUpgradeLevel(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            return _upgradeLevels.TryGetValue(id, out int lv) ? lv : 0;
        }

        public void SetUpgradeLevel(string id, int level)
        {
            if (string.IsNullOrEmpty(id)) return;
            _upgradeLevels[id] = Mathf.Max(0, level);
            NotifyChanged();
        }

        public void EnsureStarterUpgrades(string[] ids)
        {
            if (ids == null) return;
            bool changed = false;
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i];
                if (string.IsNullOrEmpty(id)) continue;
                if (!_upgradeLevels.TryGetValue(id, out int lv) || lv <= 0)
                {
                    _upgradeLevels[id] = 1;
                    changed = true;
                }
            }
            if (changed) NotifyChanged();
        }

        public int GetBeachTier()
        {
            return Mathf.Clamp((Mathf.Max(1, CurrentStage) - 1) / 2, 0, 4);
        }

        public string GetBeachTierLabel()
        {
            switch (GetBeachTier())
            {
                case 0: return "아기 모래사장";
                case 1: return "햇살 만";
                case 2: return "조개 해변";
                case 3: return "노을 곶";
                default: return "별빛 대조수 해안";
            }
        }

        public void NotifyChanged()
        {
            OnChanged?.Invoke();
        }

        public void ResetAll()
        {
            CurrentStage = 1;
            HighestUnlockedStage = 1;
            HasCompletedFirstRun = false;
            SeaGlass = 0.0;
            EverMaxTowerFloor = 0;
            EverBuiltLighthouse = false;
            EndingSeen = false;
            _upgradeLevels.Clear();
            NotifyChanged();
        }

        public SaveData ToSaveData()
        {
            var ids = new string[_upgradeLevels.Count];
            var lvs = new int[_upgradeLevels.Count];
            int i = 0;
            foreach (var kv in _upgradeLevels)
            {
                ids[i] = kv.Key;
                lvs[i] = kv.Value;
                i++;
            }

            return new SaveData
            {
                version = 2,
                tideIndex = Mathf.Clamp(CurrentStage, 1, 10),
                highestUnlockedStage = Mathf.Clamp(Mathf.Max(HighestUnlockedStage, CurrentStage), 1, 10),
                hasCompletedFirstRun = HasCompletedFirstRun,
                seaGlass = SeaGlass,
                upgradeIds = ids,
                upgradeLevels = lvs,
                everMaxTowerFloor = EverMaxTowerFloor,
                everBuiltLighthouse = EverBuiltLighthouse,
                endingSeen = EndingSeen,
                musicVolume = MusicVolume,
                sfxVolume = SfxVolume,
                run = null
            };
        }

        public void LoadFromSaveData(SaveData data)
        {
            if (data == null)
            {
                ResetAll();
                return;
            }

            CurrentStage = Mathf.Clamp(data.tideIndex <= 0 ? 1 : data.tideIndex, 1, 10);
            HighestUnlockedStage = Mathf.Clamp(Mathf.Max(data.highestUnlockedStage, CurrentStage), 1, 10);
            SeaGlass = Math.Max(0.0, data.seaGlass);
            EverMaxTowerFloor = Mathf.Max(0, data.everMaxTowerFloor);
            EverBuiltLighthouse = data.everBuiltLighthouse;
            EndingSeen = data.endingSeen;
            MusicVolume = Mathf.Clamp01(data.musicVolume);
            SfxVolume = Mathf.Clamp01(data.sfxVolume);

            _upgradeLevels.Clear();
            if (data.upgradeIds != null && data.upgradeLevels != null)
            {
                int count = Mathf.Min(data.upgradeIds.Length, data.upgradeLevels.Length);
                for (int i = 0; i < count; i++)
                {
                    if (!string.IsNullOrEmpty(data.upgradeIds[i]) && data.upgradeLevels[i] > 0)
                        _upgradeLevels[data.upgradeIds[i]] = data.upgradeLevels[i];
                }
            }
            HasCompletedFirstRun = data.hasCompletedFirstRun || SeaGlass > 0.0 || HighestUnlockedStage > 1 || _upgradeLevels.Count > 0;
            NotifyChanged();
        }
    }

    public class RunState
    {
        public string ActiveToolId { get; set; } = "dig";
        public string EquippedSandToolId { get; set; } = "hand";
        public string EquippedWaterToolId { get; set; } = "two_hands";
        public int MaxTowerFloorThisRun { get; set; }
        public int TotalBuiltCount { get; set; }
        public int CollapsedCount { get; set; }
        public int WavesClearedThisRun { get; set; }
        public bool CoreCollapsedThisRun { get; set; }
        public bool MoundRevealedThisRun { get; set; }
        public bool IsPaused { get; set; }
        public bool IsSettling { get; set; }
        public bool IsInShop { get; set; }
        public bool IsEndingShown { get; set; }
        public bool PendingContinueExpedition { get; set; }
        public bool PendingRestartExpedition { get; set; }
        public int StageStartStructures { get; set; }
        public int StageStartHelpers { get; set; }
        public int StageStartSpectators { get; set; }
        public bool TutorialFirstWaveDone { get; set; }
        public bool TutorialBuiltTower { get; set; }
        public bool TutorialGotWater { get; set; }

        public void ResetForNewRun()
        {
            ActiveToolId = "dig";
            EquippedSandToolId = "hand";
            EquippedWaterToolId = "two_hands";
            MaxTowerFloorThisRun = 0;
            TotalBuiltCount = 1; // core castle mound
            CollapsedCount = 0;
            WavesClearedThisRun = 0;
            CoreCollapsedThisRun = false;
            MoundRevealedThisRun = false;
            IsPaused = false;
            IsSettling = false;
            IsInShop = false;
            IsEndingShown = false;
            PendingContinueExpedition = false;
            PendingRestartExpedition = false;
        }

        public void ResetForNextStage()
        {
            WavesClearedThisRun = 0;
            CollapsedCount = 0;
            CoreCollapsedThisRun = false;
            IsPaused = false;
            IsSettling = false;
            IsInShop = false;
            IsEndingShown = false;
            PendingContinueExpedition = false;
            PendingRestartExpedition = false;
        }
    }
}
