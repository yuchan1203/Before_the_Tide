using System;

namespace BeforeTheTide.Core
{
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 3;

        public int version;
        public int stage = 1;
        public bool endingSeen;
        public double sand;
        public double wallHeight;
        public string[] workerIds = Array.Empty<string>();
        public int[] workerCounts = Array.Empty<int>();
        public string[] upgradeIds = Array.Empty<string>();
        public int[] upgradeLevels = Array.Empty<int>();
        public float musicVolume = 0.7f;
        public float sfxVolume = 0.8f;
    }
}
