using System;

namespace BeforeTheTide.Data
{
    public enum WorkerJob
    {
        Gather = 0,   // sand per second
        Build = 1,    // wall height per second
        Water = 2     // wall hardness, a multiplier
    }

    public enum UpgradeEffect
    {
        None = 0,
        ClickPower = 1,
        ClickShare = 2,
        HoldDig = 3,
        GatherMult = 4,
        BuildMult = 5,
        WaterMult = 6,
        AllMult = 7,
        HireDiscount = 8,
        KeepWall = 9,
        ErosionCut = 10,
        BraceTap = 11,
        BraceMax = 12,
        LongEbb = 13,
        WaveReward = 14,
        Fever = 15,
        FeverLength = 16,
        CallWave = 17
    }

    [Serializable]
    public class WorkerData
    {
        public string Id;
        public string DisplayName;
        public WorkerJob Job;
        public int Tier;             // 0..4, one per beach tier
        public double Output;
        public double BaseCost;
        public int UnlockStage = 1;
        public string ShirtHex = "#F6C744";
    }

    [Serializable]
    public class UpgradeData
    {
        public string Id;
        public string DisplayName;
        public string Description;
        public double BaseCost;
        public double CostGrowth = 1.0;
        public int MaxLevel = 1;
        public int MinStage = 1;
        public string RequiresUpgradeId;
        public UpgradeEffect Effect;
        public double EffectValue;
        public string IconId;
        public float TreeX;
        public float TreeY;
    }

    [Serializable]
    public class TideData
    {
        public int Tier;
        public string Title;
        public string SkyColorHex = "#CFEAF5";
        public string SunColorHex = "#FFF4DC";
        public string AmbientColorHex = "#D8E8EE";
        public float SunPitch = 42f;
        public float SunYaw = -30f;
        public float SunIntensity = 1.8f;
    }

    /// <summary>Everything tunable that is not a worker or an upgrade. Defaults here are what the asset is built from.</summary>
    [Serializable]
    public class BalanceData
    {
        public int MaxStage = 10;

        // Wave strength against wall strength (height x hardness)
        // Tuned per stage with PlaytestBot so an ordinary player breaks through a little late, not never
        public double[] WavePowerByStage = { 30, 720, 2.2e4, 5e5, 1.5e7, 1.4e8, 3.8e9, 6.3e10, 7.4e12, 1.1e15 };
        public double WaveStepGrowth = 0.25;     // each later wave of a stage adds this share
        public double FinalWaveMult = 1.5;
        public double EndingWaveMult = 15.0;     // the very last wave, sized for a beach full of robots

        // Pace, in seconds
        public float CalmSec = 11f;
        public float FirstCalmSec = 26f;         // the very first wave waits for the player to learn digging
        public float WarningSec = 3f;
        public float SurgeSec = 4.5f;
        public float BreachSec = 2.2f;

        // The player's own hands
        public double BaseClickSand = 1.0;
        public double BaseBuildPerSec = 0.4;

        // What a surge does to the wall
        public double ErosionPerSurge = 0.30;
        public double MaxErosionPressure = 1.5;
        public double WallKeptOnBreach = 0.5;

        // Tapping during a surge
        public double BracePerTap = 0.05;
        public double BraceMax = 0.5;
        public double BraceDecayPerSec = 0.08;

        // Rewards
        public double WaveRewardSec = 6.0;       // seconds of income
        public double WaveRewardBase = 8.0;      // grows with the stage
        public double WaveRewardStageGrowth = 5.0;
        public double StageClearRewardMult = 3.0;
        public double BreachRewardMult = 0.5;
        public double EarlyCallBonus = 0.5;

        public double HoldPressesPerSec = 5.0;

        public int HireableTiersPerJob = 2;      // older workers keep working but leave the shop
        public double WorkerCostGrowth = 1.15;
        public int[] Milestones = { 10, 25, 50, 100 };
        public double MilestoneMult = 2.0;

        public double FeverPerClick = 1.6;
        public float FeverSec = 8f;
        public double FeverMult = 2.0;

        // Beach. The stage is five looks wide; the camera backs off much slower than the wave grows
        public int GridWidth = 40;
        public int GridHeight = 24;
        public float GroundSlopeCmPerRow = 4f;
        public float CmToWorldY = 0.025f;
        public float LowTideCm = -8f;
        public float HighTideCm = 2f;
        public int CastleX = 20;
        public int[] BeachTierWidths = { 10, 14, 20, 28, 36 };
        public int[] BeachTierHeights = { 9, 11, 14, 18, 23 };
        public float[] CameraSizeByTier = { 5.0f, 6.2f, 7.6f, 9.2f, 11.0f };
        public float[] CastleZByTier = { 5.5f, 6.3f, 7.8f, 9.8f, 12.5f };
        public float[] WallZByTier = { 2.8f, 2.9f, 3.3f, 3.8f, 4.4f };
        public float[] WallWidthByTier = { 7f, 10f, 14f, 19f, 26f };
        public float[] WallHeightByTier = { 0.9f, 1.4f, 2.2f, 3.3f, 4.8f };
        public float[] WaveHeightByStage = { 0.55f, 0.75f, 1.05f, 1.4f, 1.9f, 2.5f, 3.2f, 4.1f, 5.2f, 6.5f };
        public float EndingCameraSize = 13f;
    }
}
