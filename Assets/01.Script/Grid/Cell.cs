using UnityEngine;

namespace BeforeTheTide.Grid
{
    public struct Cell
    {
        public int X;
        public int Y;
        public float BaseGroundCm;
        public string StructureId;
        public int StructureLevel;
        public float StructureHeightCm; // positive for walls/towers, negative for trench/drain
        public float Hp;
        public float MaxHp;
        public bool HasFlag;
        public bool HasRuins;
        public float RuinsHeightCm;
        public float WaterDepthCm;
        public float DisplayWaterDepthCm;
        public float Wetness; // 0..1
        public bool IsSubmergedByTide;
        public bool HasShellDrop;
        public int ShellDropAmount;
        public bool IsDriftBottle;
        public int BottleGlassAmount;
        public bool IsCoreCastle;
        public bool PreviewFlooded;
        public bool PreviewEdge;
        public bool PreviewWeakSpot;

        public bool HasStructure => !string.IsNullOrEmpty(StructureId);
        public bool IsTrenchOrDrain => HasStructure && StructureHeightCm < 0f;
        public bool IsStandingStructure => HasStructure && StructureHeightCm > 0f;

        /// <summary>
        /// Floor elevation of the sand itself (dips below BaseGroundCm when dug as trench/drain).
        /// </summary>
        public float CellFloorCm => BaseGroundCm + (StructureHeightCm < 0f ? StructureHeightCm : 0f);

        /// <summary>
        /// Effective height seen by FloodSolver and Tide submersion.
        /// Standing structures raise the height; trenches/drains lower it; standing water fills trenches.
        /// </summary>
        public float EffectiveHeightCm
        {
            get
            {
                if (StructureHeightCm > 0f)
                {
                    return BaseGroundCm + StructureHeightCm;
                }
                float floor = CellFloorCm + (HasRuins ? RuinsHeightCm : 0f);
                return Mathf.Max(floor, floor + WaterDepthCm);
            }
        }
    }
}
