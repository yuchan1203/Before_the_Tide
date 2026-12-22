using System;
using UnityEngine;

namespace BeforeTheTide.Data
{
    [Serializable]
    public struct NamedSprite
    {
        public string Id;
        public Sprite Sprite;
    }

    [CreateAssetMenu(menuName = "BeforeTheTide/Data/VisualAssetCatalog", fileName = "VisualAssetCatalog")]
    public class VisualAssetCatalogSO : ScriptableObject
    {
        [Header("Materials")]
        public Material TerrainSandMat;
        public Material SculptedSandDryMat;
        public Material SculptedSandWetMat;
        public Material SculptedSandGoldMat;
        public Material SculptedSandDamagedMat;
        public Material OceanWaterMat;
        public Material LandWaterMat;
        public Material BeachPropMat;
        public Material CastlePropMat;
        public Material PiratePropMat;
        public Material SurvivalPropMat;
        public Material WatercraftPropMat;
        public Material LighthouseBeamMat;
        public Material ParticleSandMat;
        public Material ParticleWaterMat;
        public Material ParticleSparkleMat;
        public Material ParticleFoamMat;
        public Material ParticleDustMat;

        [Header("Normalized Structure Prefabs")]
        public GameObject MoundPrefab;
        public GameObject CoreMoundPrefab;
        public GameObject TowerBasePrefab;
        public GameObject TowerMidPrefab;
        public GameObject TowerMidWindowPrefab;
        public GameObject TowerTopPrefab;
        public GameObject TowerRoofPrefab;
        public GameObject WallStraightPrefab;
        public GameObject WallCornerPrefab;
        public GameObject WallHalfPrefab;
        public GameObject GatePrefab;
        public GameObject PierPrefab;
        public GameObject SeawallBasePrefab;
        public GameObject SeawallTopPrefab;
        public GameObject SandbagPrefab;
        public GameObject FlagPrefab;
        public GameObject BeachCampPrefab;
        public GameObject DrainPrefab;
        public GameObject TreasureDecorPrefab;
        public GameObject LighthousePrefab;
        public GameObject RuinsPrefab;

        [Header("Environment & Props Prefabs")]
        public GameObject PalmTallPrefab;
        public GameObject PalmSmallPrefab;
        public GameObject PalmBendPrefab;
        public GameObject RockLargePrefab;
        public GameObject RockSmallPrefab;
        public GameObject BeachGrassPrefab;
        public GameObject ParasolPrefab;
        public GameObject BeachChairPrefab;
        public GameObject BeachBallPrefab;
        public GameObject BucketPropPrefab;
        public GameObject ShovelPropPrefab;
        public GameObject StarfishPrefab;
        public GameObject[] BoatPrefabs;
        public GameObject BuoyPrefab;
        public GameObject ShellPickupPrefab;
        public GameObject DriftBottlePrefab;

        [Header("Kenney UI 9-Slice Sprites")]
        public Sprite UiPanelCream;
        public Sprite UiPanelSand;
        public Sprite UiBtnYellow;
        public Sprite UiBtnRed;
        public Sprite UiBtnBlue;
        public Sprite UiBtnGreen;
        public Sprite UiBtnGrey;
        public Sprite UiBarBg;
        public Sprite UiBarFill;
        public Sprite UiBadgeSquare;

        [Header("2D Vector UI Icons")]
        public NamedSprite[] UiIcons;

        [Header("Skill Tree Vector Sprites")]
        public Sprite SkillTreeBgTile;
        public Sprite SkillNodeCompleted;
        public Sprite SkillNodePurchasable;
        public Sprite SkillNodeUnaffordable;
        public Sprite SkillNodeLocked;
        public Sprite SkillRibbonGreen;
        public Sprite SkillRibbonRed;
        public Sprite SkillTooltipFrame;

        public Sprite GetIcon(string id)
        {
            if (string.IsNullOrEmpty(id) || UiIcons == null) return null;
            for (int i = 0; i < UiIcons.Length; i++)
            {
                if (UiIcons[i].Id == id) return UiIcons[i].Sprite;
            }
            return null;
        }

        [Header("Kenney Audio Clips (read-only refs)")]
        public AudioClip[] DigClips;
        public AudioClip[] BuildClips;
        public AudioClip[] HeavyBuildClips;
        public AudioClip[] ShellCoinClips;
        public AudioClip[] GlassClinkClips;
        public AudioClip[] UiClickClips;
        public AudioClip[] ConfirmClips;
        public AudioClip[] ErrorClips;
        public AudioClip[] CollapseClips;
    }
}
