using System;
using System.Collections.Generic;
using BeforeTheTide.Data;

namespace BeforeTheTide.Core
{
    /// <summary>Everything that is saved. Losing a wave never removes workers, upgrades or sand.</summary>
    public class GameState
    {
        private readonly Dictionary<string, int> _workers = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _upgrades = new Dictionary<string, int>();

        public int Stage { get; set; } = 1;
        public bool EndingSeen { get; set; }
        public double Sand { get; set; }
        public double WallHeight { get; set; }
        public float MusicVolume { get; set; } = 0.7f;
        public float SfxVolume { get; set; } = 0.8f;

        public GameState() => ResetAll();

        public int GetWorkerCount(string id) => _workers.TryGetValue(id, out int n) ? n : 0;
        public void AddWorkers(string id, int count) => _workers[id] = GetWorkerCount(id) + count;
        public int GetUpgradeLevel(string id) => _upgrades.TryGetValue(id, out int n) ? n : 0;
        public void SetUpgradeLevel(string id, int level) => _upgrades[id] = level;

        public void ResetAll()
        {
            Stage = 1;
            EndingSeen = false;
            Sand = 0.0;
            WallHeight = 0.0;
            _workers.Clear();
            _upgrades.Clear();
            _upgrades[DefaultDesign.RootUpgradeId] = 1;
        }

        public SaveData ToSaveData()
        {
            var d = new SaveData
            {
                version = SaveData.CurrentVersion,
                stage = Stage,
                endingSeen = EndingSeen,
                sand = Sand,
                wallHeight = WallHeight,
                musicVolume = MusicVolume,
                sfxVolume = SfxVolume
            };
            Write(_workers, out d.workerIds, out d.workerCounts);
            Write(_upgrades, out d.upgradeIds, out d.upgradeLevels);
            return d;
        }

        public void LoadFromSaveData(SaveData d)
        {
            ResetAll();
            if (d == null) return;
            Stage = Math.Max(1, d.stage);
            EndingSeen = d.endingSeen;
            Sand = Math.Max(0.0, d.sand);
            WallHeight = Math.Max(0.0, d.wallHeight);
            MusicVolume = Math.Max(0f, Math.Min(1f, d.musicVolume));
            SfxVolume = Math.Max(0f, Math.Min(1f, d.sfxVolume));
            Read(_workers, d.workerIds, d.workerCounts);
            Read(_upgrades, d.upgradeIds, d.upgradeLevels);
        }

        private static void Write(Dictionary<string, int> from, out string[] ids, out int[] values)
        {
            ids = new string[from.Count];
            values = new int[from.Count];
            int i = 0;
            foreach (var kv in from)
            {
                ids[i] = kv.Key;
                values[i++] = kv.Value;
            }
        }

        private static void Read(Dictionary<string, int> into, string[] ids, int[] values)
        {
            if (ids == null || values == null) return;
            for (int i = 0; i < Math.Min(ids.Length, values.Length); i++)
                if (!string.IsNullOrEmpty(ids[i]) && values[i] > 0) into[ids[i]] = values[i];
        }
    }
}
