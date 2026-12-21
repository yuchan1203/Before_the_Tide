using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeforeTheTide.Core
{
    public class GameState
    {
        public int TideNumber { get; set; } = 1;
        public double SeaGlass { get; set; }
        public int EverMaxTowerFloor { get; set; }
        public bool EverBuiltLighthouse { get; set; }
        public bool EndingSeen { get; set; }
        public float MusicVolume { get; set; } = 0.7f;
        public float SfxVolume { get; set; } = 0.8f;

        private readonly Dictionary<string, int> _upgradeLevels = new Dictionary<string, int>();

        public event Action OnChanged;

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

        public int GetBeachTier()
        {
            return Mathf.Clamp(GetUpgradeLevel("beach_expand"), 0, 3);
        }

        public string GetBeachTierLabel()
        {
            switch (GetBeachTier())
            {
                case 0: return "A";
                case 1: return "B";
                case 2: return "C";
                default: return "D";
            }
        }

        public void NotifyChanged()
        {
            OnChanged?.Invoke();
        }

        public void ResetAll()
        {
            TideNumber = 1;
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
                version = 1,
                tideIndex = Mathf.Clamp(TideNumber, 1, 12),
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

            TideNumber = Mathf.Clamp(data.tideIndex <= 0 ? 1 : data.tideIndex, 1, 12);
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
        public bool IsPaused { get; set; }
        public bool IsSettling { get; set; }
        public bool IsInShop { get; set; }
        public bool IsEndingShown { get; set; }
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
            IsPaused = false;
            IsSettling = false;
            IsInShop = false;
            IsEndingShown = false;
        }
    }
}
