using System;

namespace BeforeTheTide.Data
{
    public enum ToolKind
    {
        Sand = 0,
        Water = 1
    }

    public enum HelperRole
    {
        SandPerSec = 0,
        WaterPerSec = 1,
        RepairHpPerSec = 2,
        NewBuildHpBonusPercent = 3
    }

    public enum UpgradeBranch
    {
        Root = 0,
        Build = 1,
        Gather = 2,
        Defend = 3,
        Explore = 4
    }

    public enum UpgradeEffectType
    {
        LongEbb = 0,
        EarlyStart = 1,
        StrongHands = 2,
        NeighborFriends = 3,
        BeachExpand = 4,
        Foundation = 5,
        WetSandSecret = 6,
        SpectatorRumor = 7,
        UnlockBuilding = 8,
        ReadSea = 9,
        ShellEye = 10,
        SeaGlassLens = 11,
        PrepareGreatTide = 12,
        LuckyBottle = 13,
        UnlockAction = 14,
        UnlockActiveSkill = 15,
        CoreShield = 16,
        DeepTrench = 17,
        FastDrain = 18,
        SweepRadius = 19,
        StrongWall = 20
    }

    [Serializable]
    public class BuildingData
    {
        public string Id;
        public string DisplayName;
        public float HeightPerLevelCm;
        public double BaseSandCost;
        public double BaseWaterCost;
        public double BaseShellCost;
        public float SandCostGrowth = 1f;
        public float WaterCostGrowth = 1f;
        public float HpPerLevel;
        public double AppealBase;
        public float AppealGrowth = 1f;
        public int BaseMaxLevel = 1;
        public bool FoundationScalesMaxLevel;
        public bool IsDraggable;
        public double DigSandReward;
        public bool IsOneWaveTemporary;
        public bool IsFlagAttachment;
        public bool IsShellDecor;
        public bool IsDrain;
        public bool IsGate;
        public bool IsPier;
        public bool IsStackable;
        public int UnlockTide = 1;
        public string UnlockUpgradeId;
        public string RoleSummary;
        public string TintHex = "#C8A26E";
        public string HotkeyLabel;
    }

    [Serializable]
    public class ToolData
    {
        public string Id;
        public string DisplayName;
        public ToolKind Kind;
        public double Power;
        public double ShellCost;
        public bool TrenchDoubleCell;
        public bool TowerDoubleFloor;
        public int TierIndex;
        public string Note;
    }

    [Serializable]
    public class HelperData
    {
        public string Id;
        public string DisplayName;
        public HelperRole Role;
        public double ValuePerUnit;
        public double BaseShellCost;
        public float CostGrowth = 1.15f;
        public int MaxCount; // 0 = unlimited
        public int[] Milestones = new[] { 10, 25, 50 };
        public int UnlockTide = 1;
        public string Description;
        public string ShirtHex = "#F6C744";
    }

    [Serializable]
    public class UpgradeData
    {
        public string Id;
        public UpgradeBranch Branch;
        public string DisplayName;
        public string Description;
        public int BaseCost;
        public float CostGrowth = 1f;
        public int[] FixedCosts;
        public int MaxLevel = 1;
        public int MinTide = 1;
        public string RequiresUpgradeId;
        public int RequiresBeachLevel;
        public int RequiresTowerFloor;
        public bool RequiresLighthouseBuilt;
        public UpgradeEffectType EffectType;
        public float EffectValue;
        public string TargetId;
        public bool IsActionUnlock;
        public float TreeX;
        public float TreeY;
        public string IconTag;
    }

    [Serializable]
    public class TideData
    {
        public int TideNumber = 1;
        public string Title;
        public string UnlockSummary;
        public string SkyColorHex = "#CFEAF5";
        public string SunColorHex = "#FFF4DC";
        public string AmbientColorHex = "#D8E8EE";
        public float SunPitch = 42f;
        public float SunYaw = -30f;
        public float SunIntensity = 1.8f;
        public float WaveHeightOverride;
        public float WaveVolumeOverride;
        public int TargetSeaGlass;
        public bool IsNightFinale;
    }

    [Serializable]
    public class TipData
    {
        public string Id;
        public string Text;
        public int MinTide = 1;
        public string ConditionKey;
    }

    [Serializable]
    public class BalanceData
    {
        public int GridWidth = 40;
        public int GridHeight = 24;
        public float GroundSlopeCmPerRow = 4f;
        public float CmToWorldY = 0.025f;

        public float LowTideCm = -8f;
        public float HighTideCm = 12f;
        public float BaseRunDurationSec = 180f;
        public float LongEbbBonusSecPerLv = 2.5f;
        public float GreatTideDurationSec = 600f;
        public double BaseStartSand = 25.0;
        public double BaseStartWater = 8.0;
        public int MaxStage = 10;
        public float BasePassiveSandPerSec = 2.0f;
        public float BasePassiveWaterPerSec = 0.6f;
        public double WaveClearSandBonus = 15.0;
        public double WaveClearWaterBonus = 4.0;
        public float BaseSeaGlassPerSec = 0.30f;
        public float SeaGlassStageGrowth = 1.35f;
        public float VictorySeaGlassMult = 1.5f;
        public int DigsPerTrenchLevel = 4;
        public float SmartRepairThreshold = 0.98f;
        public float EbbHealRatio = 0.30f;
        public int CheckpointInterval = 5;

        // Starter kit: upgrades granted at level >= 1 on every new/loaded save.
        // Parents must be included so the skill tree never shows an owned node under an unowned parent.
        public string[] StarterUpgradeIds = new[]
        {
            "core_seed", "unlock_water_wall",
            "strong_hands", "unlock_hold_dig", "unlock_drag_build",
            "core_shield", "unlock_trench", "unlock_sandbag"
        };
        public float CoreCastleBaseHp = 32f;
        public float FeverChargeMax = 100f;
        public float FeverDurationSec = 10f;
        public float FeverMultiplier = 2.0f;
        public float EarlyWaveShellBonus = 0.5f;
        public float BaseDriftBottleChance = 0.25f;

        public float WaveIntervalSec = 12f;
        public float WavePreviewSec = 3.0f;
        public float WaveSurgeSec = 4.5f;
        public float LiveResolveIntervalSec = 0.2f;
        public float LiveSurgeStartRatio = 0.35f;
        public float LiveDamageScale = 1.35f;
        public float BuildBlockWaterDepthCm = 1.0f;
        public float SlowMoScale = 0.35f;
        public float SlowMoSec = 0.7f;
        public float NearMissCm = 3.0f;
        public int NearMissShellPerStage = 5;
        public float WaveDrainAnimSec = 8f;
        public float WetSandDrySec = 18f;

        public float RapidTampCooldownSec = 22f;
        public float RapidTampHealRatio = 0.45f;
        public float RapidTampShieldSec = 5f;
        public float RapidTampDamageMult = 0.5f;
        public float WaveBreakerCooldownSec = 28f;
        public float WaveBreakerCutRatio = 0.40f;
        public float WaveBreakerDamageMult = 0.55f;

        public float WaveBaseHeightCm = 10f;
        public float WaveHeightPerTideCm = 6f;
        public float WaveBaseVolume = 60f;
        public float WaveVolumeGrowth = 1.5f;

        public int BigWaveEveryN = 5;
        public float BigWaveHeightMult = 1.5f;
        public float BigWaveVolumeMult = 3f;

        public float HighTideWaveHeightMult = 2f;
        public float HighTideWaveVolumeMult = 10f;

        public float GreatTideHeightMult = 2.5f;
        public float GreatTideVolumeMult = 20f;

        public float WaterDistanceRate = 0.04f;
        public float RuinsHeightRatio = 0.3f;
        public float RuinsRebuildCostRatio = 0.5f;

        public double RepairSandCost = 2.0;
        public float RepairHpGain = 14f;
        public float RepairHpThreshold = 0.5f;

        public float OvertopDamageMult = 3f;
        public float AdjacentDamageMult = 1f;
        public float FrontRowAdjacentMult = 2f;
        public float StandingWaterDamagePerSec = 0.5f;

        public float NaturalSeepageCmPerSec = 2f;
        public float DrainChannelBonusCmPerSec = 8f;

        public double ShellPerAppealSec = 0.1;
        public float WaveShellVolumeDivisor = 40f;
        public int MaxSpectatorsVisual = 60;
        public int MaxHelpersVisual = 30;

        public double SettlementAppealMult = 60.0;
        public double SettlementShellMult = 0.2;
        public double SettlementTowerFloorMult = 50.0;

        public int[] BeachTierWidths = new[] { 8, 14, 22, 30, 40 };
        public int[] BeachTierHeights = new[] { 8, 10, 14, 18, 24 };
        public float[] BeachTierOrthoSizes = new[] { 4.8f, 6.8f, 9.6f, 12.6f, 15.8f };
        public float EndingOrthoSize = 19.0f;

        public int CoreCastleX = 20;
        public int CoreCastleY = 5;
    }
}
