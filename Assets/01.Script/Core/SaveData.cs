using System;

namespace BeforeTheTide.Core
{
    [Serializable]
    public class SaveData
    {
        public int version = 2;
        public int tideIndex = 1; // currentStage 1..50
        public int highestUnlockedStage = 1; // 1..50
        public bool hasCompletedFirstRun;
        public double seaGlass;
        public string[] upgradeIds = Array.Empty<string>();
        public int[] upgradeLevels = Array.Empty<int>();
        public int everMaxTowerFloor;
        public bool everBuiltLighthouse;
        public bool endingSeen;
        public float musicVolume = 0.7f;
        public float sfxVolume = 0.8f;
        public RunSnapshot run;
    }

    [Serializable]
    public class RunSnapshot
    {
        public float elapsed;
        public double sand;
        public double water;
        public double shells;
        public short[] ground;
        public byte[] structure;
        public byte[] level;
        public short[] hp;
        public int[] helperCounts;
        public string[] toolIds;
    }
}
