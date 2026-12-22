using System;
using System.Collections.Generic;
using System.IO;
using BeforeTheTide.Data;
using UnityEditor;
using UnityEngine;

namespace BeforeTheTide.Editor
{
    /// <summary>
    /// Bakes normalized prefabs, URP materials, copied UI/Particle sprites, and audio references
    /// into Assets/02.Prefab, Assets/04.Image, and Assets/03.Data/VisualAssetCatalog.asset.
    /// NEVER modifies or deletes any file inside Assets/ThirdParty/.
    /// </summary>
    public static class AssetPrefabBaker
    {
        private const string ThirdParty = "Assets/ThirdParty";
        private const string CastleFbx = ThirdParty + "/kenney_castle-kit/Models/FBX format";
        private const string PirateFbx = ThirdParty + "/kenney_pirate-kit/Models/FBX format";
        private const string SurvivalFbx = ThirdParty + "/kenney_survival-kit/Models/FBX format";
        private const string WatercraftFbx = ThirdParty + "/kenney_watercraft-pack/Models/FBX format";
        private const string BeachFbx = ThirdParty + "/Beach_Low_Poly_Pack_FREE/Beach_Low_Poly_Pack_FREE/FBX";
        private const string KyriseObj = ThirdParty + "/kyrises-voxel-beach-environment-pack/obj";

        private const string MatDir = "Assets/04.Image/Materials";
        private const string UiDir = "Assets/04.Image/UI";
        private const string ParticleDir = "Assets/04.Image/Particles";
        private const string PrefabStructDir = "Assets/02.Prefab/Structures";
        private const string PrefabEnvDir = "Assets/02.Prefab/Environment";
        private const string PrefabPropDir = "Assets/02.Prefab/Props";
        private const string CatalogPath = "Assets/03.Data/VisualAssetCatalog.asset";

        public static VisualAssetCatalogSO BakeAll()
        {
            EnsureFolder(MatDir);
            EnsureFolder(UiDir);
            EnsureFolder(ParticleDir);
            EnsureFolder(PrefabStructDir);
            EnsureFolder(PrefabEnvDir);
            EnsureFolder(PrefabPropDir);
            EnsureFolder("Assets/03.Data");

            var cat = AssetDatabase.LoadAssetAtPath<VisualAssetCatalogSO>(CatalogPath);
            if (cat == null)
            {
                cat = ScriptableObject.CreateInstance<VisualAssetCatalogSO>();
                AssetDatabase.CreateAsset(cat, CatalogPath);
            }

            BakeMaterials(cat);
            BakeUiSprites(cat);
            BakeParticles(cat);
            BakeStructurePrefabs(cat);
            BakeEnvironmentAndProps(cat);
            BindAudioClips(cat);

            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
            return cat;
        }

        private static void BakeMaterials(VisualAssetCatalogSO cat)
        {
            cat.TerrainSandMat = MakeSandMat("Mat_ToonSand.mat", Color.white, true, null, 0.03f, 0.06f, 0.08f, Color.black);
            cat.SculptedSandDryMat = MakeSandMat("Mat_SculptedSand_Dry.mat", Hex("#E0B77E"), false, null, 0.045f, 0.12f, 0.16f, Color.black, 0.26f);
            cat.SculptedSandWetMat = MakeSandMat("Mat_SculptedSand_Wet.mat", Hex("#C98F55"), false, null, 0.045f, 0.16f, 0.18f, Color.black, 0.30f);
            cat.SculptedSandGoldMat = MakeSandMat("Mat_SculptedSand_Gold.mat", Hex("#F4B942"), false, null, 0.040f, 0.14f, 0.22f, new Color(0.10f, 0.05f, 0.00f), 0.24f);
            cat.SculptedSandDamagedMat = MakeSandMat("Mat_SculptedSand_Damaged.mat", Hex("#8F5F3C"), false, null, 0.08f, 0.04f, 0.08f, new Color(0.10f, 0.01f, 0.01f), 0.34f);

            cat.BeachPropMat = MakeSandMat("Mat_ToonProp_Beach.mat", Color.white, false, LoadTex(ThirdParty + "/Beach_Low_Poly_Pack_FREE/Beach_Low_Poly_Pack_FREE/Textures/Textures.png"), 0f, 0.05f, 0.14f, Color.black, 0.18f);
            cat.CastlePropMat = MakeSandMat("Mat_ToonProp_Castle.mat", Color.white, false, LoadTex(CastleFbx + "/Textures/colormap.png"), 0f, 0.05f, 0.14f, Color.black, 0.18f);
            cat.PiratePropMat = MakeSandMat("Mat_ToonProp_Pirate.mat", Color.white, false, LoadTex(PirateFbx + "/Textures/colormap.png"), 0f, 0.05f, 0.14f, Color.black, 0.18f);
            cat.SurvivalPropMat = MakeSandMat("Mat_ToonProp_Survival.mat", Color.white, false, LoadTex(SurvivalFbx + "/Textures/colormap.png"), 0f, 0.05f, 0.14f, Color.black, 0.18f);
            cat.WatercraftPropMat = MakeSandMat("Mat_ToonProp_Watercraft.mat", Color.white, false, LoadTex(WatercraftFbx + "/Textures/colormap.png"), 0f, 0.05f, 0.18f, Color.black, 0.10f);

            cat.OceanWaterMat = MakeWaterMat("Mat_ToonWater_Ocean.mat", new Color(0.45f, 0.84f, 0.80f, 0.62f), new Color(0.10f, 0.44f, 0.60f, 0.98f), 0.040f, 1.20f, 0.68f, 0.50f, 0f, 3000);
            cat.LandWaterMat = MakeWaterMat("Mat_ToonWater_Land.mat", new Color(0.42f, 0.80f, 0.82f, 0.80f), new Color(0.12f, 0.48f, 0.64f, 0.95f), 0.012f, 1.60f, 1.25f, 0.10f, 1f, 3010);

            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var beamMat = CreateOrLoadMat(MatDir + "/Mat_LighthouseBeam.mat", unlit);
            beamMat.SetColor("_BaseColor", new Color(1f, 0.93f, 0.58f, 0.24f));
            beamMat.SetFloat("_Surface", 1f);
            beamMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            beamMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            beamMat.SetInt("_ZWrite", 0);
            beamMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            DrawAfterWater(beamMat, 40);
            EditorUtility.SetDirty(beamMat);
            cat.LighthouseBeamMat = beamMat;
        }

        private static void BakeUiSprites(VisualAssetCatalogSO cat)
        {
            string uiBase = ThirdParty + "/kenney_ui-pack/PNG";
            cat.UiPanelCream = CopyAndImportSprite(uiBase + "/Grey/Default/button_rectangle_depth_flat.png", UiDir + "/ui_panel_cream.png", 12);
            cat.UiPanelSand = CopyAndImportSprite(uiBase + "/Grey/Default/button_rectangle_flat.png", UiDir + "/ui_panel_sand.png", 10);
            cat.UiBtnYellow = CopyAndImportSprite(uiBase + "/Yellow/Default/button_rectangle_depth_gloss.png", UiDir + "/ui_btn_yellow.png", 12);
            cat.UiBtnRed = CopyAndImportSprite(uiBase + "/Red/Default/button_rectangle_depth_gloss.png", UiDir + "/ui_btn_red.png", 12);
            cat.UiBtnBlue = CopyAndImportSprite(uiBase + "/Blue/Default/button_rectangle_depth_gloss.png", UiDir + "/ui_btn_blue.png", 12);
            cat.UiBtnGreen = CopyAndImportSprite(uiBase + "/Green/Default/button_rectangle_depth_gloss.png", UiDir + "/ui_btn_green.png", 12);
            cat.UiBtnGrey = CopyAndImportSprite(uiBase + "/Grey/Default/button_rectangle_depth_border.png", UiDir + "/ui_btn_grey.png", 12);
            cat.UiBarBg = CopyAndImportSprite(uiBase + "/Grey/Default/button_rectangle_border.png", UiDir + "/ui_bar_bg.png", 8);
            cat.UiBarFill = CopyAndImportSprite(uiBase + "/Blue/Default/button_rectangle_gloss.png", UiDir + "/ui_bar_fill.png", 8);
            cat.UiBadgeSquare = CopyAndImportSprite(uiBase + "/Grey/Default/button_square_depth_flat.png", UiDir + "/ui_badge_sq.png", 10);
        }

        private static void BakeParticles(VisualAssetCatalogSO cat)
        {
            string pBase = ThirdParty + "/kenney_particle-pack/PNG (Transparent)";
            var dirtTex = CopyAndImportParticleTex(pBase + "/dirt_01.png", ParticleDir + "/pt_dirt.png");
            var smokeTex = CopyAndImportParticleTex(pBase + "/smoke_04.png", ParticleDir + "/pt_smoke.png");
            var sparkTex = CopyAndImportParticleTex(pBase + "/spark_01.png", ParticleDir + "/pt_spark.png");
            var starTex = CopyAndImportParticleTex(pBase + "/star_07.png", ParticleDir + "/pt_star.png");
            var circleTex = CopyAndImportParticleTex(pBase + "/circle_05.png", ParticleDir + "/pt_circle.png");

            cat.ParticleSandMat = MakeParticleMat("Mat_Pt_Sand.mat", dirtTex, new Color(0.92f, 0.80f, 0.56f, 0.92f), false);
            cat.ParticleWaterMat = MakeParticleMat("Mat_Pt_Water.mat", circleTex, new Color(0.76f, 0.95f, 0.96f, 0.90f), false);
            cat.ParticleFoamMat = MakeParticleMat("Mat_Pt_Foam.mat", smokeTex, new Color(1f, 1f, 1f, 0.78f), false);
            cat.ParticleSparkleMat = MakeParticleMat("Mat_Pt_Sparkle.mat", starTex, new Color(1f, 0.86f, 0.28f, 1f), true);
            cat.ParticleDustMat = MakeParticleMat("Mat_Pt_Dust.mat", smokeTex, new Color(0.84f, 0.74f, 0.56f, 0.72f), false);
            _ = sparkTex;
        }

        private static void BakeStructurePrefabs(VisualAssetCatalogSO cat)
        {
            cat.MoundPrefab = BakeMound(cat);
            cat.CoreMoundPrefab = BakeCoreMound(cat);

            // Use fitByHeight=false on all Castle Kit modular parts to preserve exact Kenney proportions!
            cat.TowerBasePrefab = BakeSingle(CastleFbx + "/tower-square-base.fbx", PrefabStructDir + "/Struct_TowerBase.prefab", cat.SculptedSandWetMat, 0.94f, 1.2f, false);
            cat.TowerMidPrefab = BakeSingle(CastleFbx + "/tower-square-mid.fbx", PrefabStructDir + "/Struct_TowerMid.prefab", cat.SculptedSandWetMat, 0.88f, 1.2f, false);
            cat.TowerMidWindowPrefab = BakeSingle(CastleFbx + "/tower-square-mid-windows.fbx", PrefabStructDir + "/Struct_TowerMidWin.prefab", cat.SculptedSandWetMat, 0.88f, 1.2f, false);
            cat.TowerTopPrefab = BakeSingle(CastleFbx + "/tower-square-top.fbx", PrefabStructDir + "/Struct_TowerTop.prefab", cat.SculptedSandDryMat, 0.98f, 0.8f, false);
            cat.TowerRoofPrefab = BakeSingle(CastleFbx + "/tower-square-roof.fbx", PrefabStructDir + "/Struct_TowerRoof.prefab", cat.SculptedSandGoldMat, 1.02f, 1.1f, false);

            // Kenney walls & gates are authored along the Z axis; rotate 90 deg so default 0 deg faces East-West!
            cat.WallStraightPrefab = BakeSingle(CastleFbx + "/wall.fbx", PrefabStructDir + "/Struct_WallStraight.prefab", cat.SculptedSandWetMat, 1.06f, 1.2f, false, 90f);
            cat.WallCornerPrefab = BakeSingle(CastleFbx + "/wall-corner.fbx", PrefabStructDir + "/Struct_WallCorner.prefab", cat.SculptedSandWetMat, 1.06f, 1.2f, false, 0f);
            cat.WallHalfPrefab = BakeSingle(CastleFbx + "/wall-half.fbx", PrefabStructDir + "/Struct_WallHalf.prefab", cat.SculptedSandWetMat, 1.04f, 0.9f, false, 90f);

            cat.GatePrefab = BakeSingle(CastleFbx + "/gate.fbx", PrefabStructDir + "/Struct_Gate.prefab", cat.SculptedSandGoldMat, 1.12f, 1.4f, false, 90f);
            cat.PierPrefab = BakeSingle(PirateFbx + "/structure-platform-dock.fbx", PrefabStructDir + "/Struct_Pier.prefab", cat.PiratePropMat, 1.12f, 0.95f, false);
            cat.SeawallBasePrefab = BakeSingle(CastleFbx + "/wall-stud.fbx", PrefabStructDir + "/Struct_SeawallBase.prefab", cat.SculptedSandWetMat, 1.08f, 1.3f, false, 90f);
            cat.SeawallTopPrefab = BakeSingle(CastleFbx + "/wall-narrow.fbx", PrefabStructDir + "/Struct_SeawallTop.prefab", cat.SculptedSandDryMat, 1.05f, 1.0f, false, 90f);

            cat.SandbagPrefab = BakeSingle(PirateFbx + "/rocks-sand-a.fbx", PrefabStructDir + "/Struct_Sandbag.prefab", cat.SculptedSandDryMat, 0.98f, 0.55f, false);
            cat.FlagPrefab = BakeFlag(cat);
            cat.BeachCampPrefab = BakeBeachCamp(cat);
            cat.DrainPrefab = BakeSingle(CastleFbx + "/bridge-straight.fbx", PrefabStructDir + "/Struct_Drain.prefab", cat.CastlePropMat, 1.02f, 0.55f, false);
            cat.TreasureDecorPrefab = BakeTreasureDecor(cat);
            cat.LighthousePrefab = BakeLighthouse(cat);
            cat.RuinsPrefab = BakeSingle(CastleFbx + "/rocks-small.fbx", PrefabStructDir + "/Struct_Ruins.prefab", cat.SculptedSandDamagedMat, 0.88f, 0.30f, false);
        }

        private static GameObject BakeMound(VisualAssetCatalogSO cat)
        {
            // The source dune is almost flat; stretch it inside a clean root (the root scale is animated)
            var root = new GameObject("Struct_Mound");
            var dune = InstantiateNormalized(BeachFbx + "/Terrain_Kit/sand_dune.fbx", cat.SculptedSandDryMat, 0.98f, 0.55f, false);
            if (dune != null)
            {
                dune.transform.SetParent(root.transform, false);
                dune.transform.localScale = new Vector3(1f, 0.46f / MeasureHeight(dune), 1.25f);
            }
            return SaveAndDestroy(root, PrefabStructDir + "/Struct_Mound.prefab");
        }

        /// <summary>
        /// The thing the player protects must read first on screen (Docs/09 rule 3-2):
        /// a bucket-molded golden keep on a heap, with a tall red flag.
        /// </summary>
        private static GameObject BakeCoreMound(VisualAssetCatalogSO cat)
        {
            var root = new GameObject("Struct_CoreMound");
            var mound = InstantiateNormalized(BeachFbx + "/Terrain_Kit/sand_dune.fbx", cat.SculptedSandGoldMat, 1.30f, 0.34f, false);
            if (mound != null) mound.transform.SetParent(root.transform, false);

            float y = 0.10f;
            var keep = InstantiateNormalized(CastleFbx + "/tower-square-base.fbx", cat.SculptedSandGoldMat, 0.74f, 0.62f, false);
            if (keep != null)
            {
                keep.transform.SetParent(root.transform, false);
                keep.transform.localPosition = new Vector3(0f, y, 0f);
                y = MeasureTopY(keep);
            }
            var top = InstantiateNormalized(CastleFbx + "/tower-square-top.fbx", cat.SculptedSandGoldMat, 0.80f, 0.42f, false);
            if (top != null)
            {
                top.transform.SetParent(root.transform, false);
                top.transform.localPosition = new Vector3(0f, y, 0f);
                y = MeasureTopY(top);
            }
            var flag = CreateRedFlag(cat, 0.95f);
            flag.transform.SetParent(root.transform, false);
            flag.transform.localPosition = new Vector3(0f, y - 0.08f, 0f);
            return SaveAndDestroy(root, PrefabStructDir + "/Struct_CoreMound.prefab");
        }

        private static GameObject CreateRedFlag(VisualAssetCatalogSO cat, float height)
        {
            var poleMat = MakeSandMat("Mat_FlagPole.mat", Hex("#FFF6E4"), false, null, 0f, 0.05f, 0.10f, Color.black);
            var clothMat = MakeSandMat("Mat_FlagRed.mat", Hex("#E8483B"), false, null, 0f, 0.05f, 0.10f, new Color(0.10f, 0.01f, 0.01f));

            // Names contain "Flag" so StructureVisualFactory keeps these materials on sand overrides
            var root = new GameObject("Flag");
            AddFlagPart(root.transform, "FlagPole", new Vector3(0f, height * 0.5f, 0f), new Vector3(0.055f, height, 0.055f), 0f, poleMat);
            AddFlagPart(root.transform, "FlagClothA", new Vector3(0.20f, height - 0.17f, 0f), new Vector3(0.36f, 0.28f, 0.035f), -8f, clothMat);
            AddFlagPart(root.transform, "FlagClothB", new Vector3(0.47f, height - 0.15f, -0.03f), new Vector3(0.24f, 0.18f, 0.035f), 14f, clothMat);
            return root;
        }

        private static void AddFlagPart(Transform parent, string name, Vector3 pos, Vector3 scale, float yaw, Material mat)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            StripCollider(part);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = pos;
            part.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static GameObject BakeFlag(VisualAssetCatalogSO cat)
        {
            var root = CreateRedFlag(cat, 0.92f);
            root.name = "Struct_Flag";
            return SaveAndDestroy(root, PrefabStructDir + "/Struct_Flag.prefab");
        }

        private static GameObject BakeBeachCamp(VisualAssetCatalogSO cat)
        {
            var root = new GameObject("Struct_BeachCamp");
            var tent = InstantiateNormalized(SurvivalFbx + "/tent-canvas.fbx", cat.SurvivalPropMat, 0.78f, 0.62f, false);
            if (tent != null)
            {
                tent.transform.SetParent(root.transform, false);
                tent.transform.localPosition = new Vector3(0f, 0f, 0.14f);
            }
            var para = InstantiateNormalized(BeachFbx + "/parasol.fbx", cat.BeachPropMat, 0.56f, 0.76f, true);
            if (para != null)
            {
                para.transform.SetParent(root.transform, false);
                para.transform.localPosition = new Vector3(-0.24f, 0f, -0.22f);
            }
            var chair = InstantiateNormalized(BeachFbx + "/beach_chair.fbx", cat.BeachPropMat, 0.34f, 0.28f, false);
            if (chair != null)
            {
                chair.transform.SetParent(root.transform, false);
                chair.transform.localPosition = new Vector3(0.24f, 0f, -0.24f);
                chair.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }
            return SaveAndDestroy(root, PrefabStructDir + "/Struct_BeachCamp.prefab");
        }

        private static GameObject BakeTreasureDecor(VisualAssetCatalogSO cat)
        {
            var root = new GameObject("Struct_TreasureDecor");
            var chest = InstantiateNormalized(PirateFbx + "/chest.fbx", cat.PiratePropMat, 0.56f, 0.42f, false);
            if (chest != null)
            {
                chest.transform.SetParent(root.transform, false);
                chest.transform.localPosition = new Vector3(0f, 0f, 0.08f);
            }
            var ball = InstantiateNormalized(BeachFbx + "/beach_ball.fbx", cat.BeachPropMat, 0.28f, 0.28f, false);
            if (ball != null)
            {
                ball.transform.SetParent(root.transform, false);
                ball.transform.localPosition = new Vector3(0.28f, 0f, -0.24f);
            }
            return SaveAndDestroy(root, PrefabStructDir + "/Struct_TreasureDecor.prefab");
        }

        private static GameObject BakeLighthouse(VisualAssetCatalogSO cat)
        {
            var root = new GameObject("Struct_Lighthouse");
            float y = 0f;

            var b = InstantiateNormalized(CastleFbx + "/tower-hexagon-base.fbx", cat.CastlePropMat, 1.06f, 1.2f, false);
            if (b != null) { b.transform.SetParent(root.transform, false); y = MeasureTopY(b); }

            for (int i = 0; i < 2; i++)
            {
                var m = InstantiateNormalized(CastleFbx + "/tower-hexagon-mid.fbx", i == 0 ? cat.SculptedSandDryMat : cat.CastlePropMat, 0.92f, 1.2f, false);
                if (m != null)
                {
                    m.transform.SetParent(root.transform, false);
                    m.transform.localPosition = new Vector3(0f, y, 0f);
                    y += MeasureHeight(m) * 0.94f;
                }
            }
            var top = InstantiateNormalized(CastleFbx + "/tower-hexagon-top.fbx", cat.SculptedSandGoldMat, 1.00f, 1.0f, false);
            if (top != null)
            {
                top.transform.SetParent(root.transform, false);
                top.transform.localPosition = new Vector3(0f, y, 0f);
                y += MeasureHeight(top) * 0.9f;
            }
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lamp.name = "LampGlow";
            StripCollider(lamp);
            lamp.transform.SetParent(root.transform, false);
            lamp.transform.localPosition = new Vector3(0f, y + 0.14f, 0f);
            lamp.transform.localScale = Vector3.one * 0.42f;
            var lampMat = CreateOrLoadMat(MatDir + "/Mat_LighthouseLamp.mat", Shader.Find("BeforeTheTide/ToonSand"));
            lampMat.SetColor("_BaseColor", new Color(1f, 0.92f, 0.55f, 1f));
            lampMat.SetColor("_EmissionColor", new Color(1.1f, 0.85f, 0.32f, 1f));
            lampMat.SetFloat("_UseVertexColor", 0f);
            lampMat.SetFloat("_UseBaseMap", 0f);
            EditorUtility.SetDirty(lampMat);
            lamp.GetComponent<MeshRenderer>().sharedMaterial = lampMat;

            var beamPivot = new GameObject("BeamPivot");
            beamPivot.transform.SetParent(root.transform, false);
            beamPivot.transform.localPosition = new Vector3(0f, y + 0.14f, 0f);
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "SearchBeam";
            StripCollider(beam);
            beam.transform.SetParent(beamPivot.transform, false);
            beam.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            beam.transform.localPosition = new Vector3(0f, 0f, 3.0f);
            beam.transform.localScale = new Vector3(0.55f, 3.0f, 0.16f);
            var bmr = beam.GetComponent<MeshRenderer>();
            bmr.sharedMaterial = cat.LighthouseBeamMat;
            bmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            return SaveAndDestroy(root, PrefabStructDir + "/Struct_Lighthouse.prefab");
        }

        private static float MeasureHeight(GameObject go)
        {
            var rends = go.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return 0.5f;
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return Mathf.Max(0.1f, b.size.y);
        }

        private static float MeasureTopY(GameObject go)
        {
            var rends = go.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return 0.5f;
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return Mathf.Max(0.1f, b.max.y);
        }

        private static void BakeEnvironmentAndProps(VisualAssetCatalogSO cat)
        {
            cat.PalmTallPrefab = BakeSingle(BeachFbx + "/Terrain_Kit/palm_tree.fbx", PrefabEnvDir + "/Env_PalmTall.prefab", cat.BeachPropMat, 2.2f, 3.2f, true);
            cat.PalmSmallPrefab = BakeSingle(BeachFbx + "/Terrain_Kit/palm_tree_small.fbx", PrefabEnvDir + "/Env_PalmSmall.prefab", cat.BeachPropMat, 1.5f, 2.0f, true);
            cat.PalmBendPrefab = BakeSingle(PirateFbx + "/palm-detailed-bend.fbx", PrefabEnvDir + "/Env_PalmBend.prefab", cat.PiratePropMat, 2.1f, 3.0f, true);
            cat.RockLargePrefab = BakeSingle(BeachFbx + "/Terrain_Kit/rock_large.fbx", PrefabEnvDir + "/Env_RockLarge.prefab", cat.BeachPropMat, 2.2f, 1.4f, false);
            cat.RockSmallPrefab = BakeSingle(BeachFbx + "/Terrain_Kit/rock_small.fbx", PrefabEnvDir + "/Env_RockSmall.prefab", cat.BeachPropMat, 1.0f, 0.65f, false);
            cat.BeachGrassPrefab = BakeSingle(BeachFbx + "/Terrain_Kit/beach_grass.fbx", PrefabEnvDir + "/Env_BeachGrass.prefab", cat.BeachPropMat, 1.0f, 0.60f, false);

            cat.ParasolPrefab = BakeSingle(BeachFbx + "/parasol.fbx", PrefabPropDir + "/Prop_Parasol.prefab", cat.BeachPropMat, 1.7f, 1.8f, true);
            cat.BeachChairPrefab = BakeSingle(BeachFbx + "/beach_chair.fbx", PrefabPropDir + "/Prop_BeachChair.prefab", cat.BeachPropMat, 0.9f, 0.65f, false);
            cat.BeachBallPrefab = BakeSingle(BeachFbx + "/beach_ball.fbx", PrefabPropDir + "/Prop_BeachBall.prefab", cat.BeachPropMat, 0.55f, 0.55f, false);
            cat.BucketPropPrefab = BakeSingle(BeachFbx + "/bucket.fbx", PrefabPropDir + "/Prop_Bucket.prefab", cat.BeachPropMat, 0.48f, 0.48f, true);
            cat.ShovelPropPrefab = BakeSingle(SurvivalFbx + "/tool-shovel.fbx", PrefabPropDir + "/Prop_Shovel.prefab", cat.SurvivalPropMat, 0.42f, 0.78f, true);
            cat.StarfishPrefab = BakeSingle(KyriseObj + "/sea-star/sea-star.obj", PrefabPropDir + "/Prop_Starfish.prefab", cat.SculptedSandGoldMat, 0.55f, 0.16f, false);

            var boats = new List<GameObject>();
            var b1 = BakeSingle(WatercraftFbx + "/boat-sail-a.fbx", PrefabEnvDir + "/Boat_SailA.prefab", cat.WatercraftPropMat, 2.2f, 2.6f, false);
            var b2 = BakeSingle(WatercraftFbx + "/boat-sail-b.fbx", PrefabEnvDir + "/Boat_SailB.prefab", cat.WatercraftPropMat, 2.0f, 2.4f, false);
            var b3 = BakeSingle(WatercraftFbx + "/boat-fishing-small.fbx", PrefabEnvDir + "/Boat_Fishing.prefab", cat.WatercraftPropMat, 1.9f, 1.2f, false);
            var b4 = BakeSingle(PirateFbx + "/boat-row-small.fbx", PrefabEnvDir + "/Boat_Row.prefab", cat.PiratePropMat, 1.4f, 0.6f, false);
            if (b1 != null) boats.Add(b1);
            if (b2 != null) boats.Add(b2);
            if (b3 != null) boats.Add(b3);
            if (b4 != null) boats.Add(b4);
            cat.BoatPrefabs = boats.ToArray();

            cat.BuoyPrefab = BakeSingle(WatercraftFbx + "/buoy-flag.fbx", PrefabEnvDir + "/Prop_Buoy.prefab", cat.WatercraftPropMat, 0.65f, 0.95f, true);
            cat.ShellPickupPrefab = BakeSingle(KyriseObj + "/sea-star/sea-star.obj", PrefabPropDir + "/Pickup_Shell.prefab", cat.SculptedSandGoldMat, 0.55f, 0.24f, false);
            cat.DriftBottlePrefab = BakeSingle(PirateFbx + "/bottle-large.fbx", PrefabPropDir + "/Pickup_DriftBottle.prefab", cat.PiratePropMat, 0.45f, 0.68f, true);
        }

        private static void BindAudioClips(VisualAssetCatalogSO cat)
        {
            string iface = ThirdParty + "/kenney_interface-sounds/Audio";
            string ui = ThirdParty + "/kenney_ui-audio/Audio";
            string rpg = ThirdParty + "/kenney_rpg-audio/Audio";

            cat.DigClips = LoadClips(rpg + "/footstep01.ogg", rpg + "/footstep03.ogg", rpg + "/footstep05.ogg", rpg + "/dropLeather.ogg");
            cat.BuildClips = LoadClips(iface + "/drop_001.ogg", iface + "/drop_002.ogg", iface + "/drop_003.ogg");
            cat.HeavyBuildClips = LoadClips(iface + "/bong_001.ogg", rpg + "/chop.ogg", iface + "/drop_004.ogg");
            cat.ShellCoinClips = LoadClips(rpg + "/handleCoins.ogg", rpg + "/handleCoins2.ogg", iface + "/pluck_001.ogg", iface + "/pluck_002.ogg");
            cat.GlassClinkClips = LoadClips(iface + "/glass_001.ogg", iface + "/glass_002.ogg", iface + "/glass_003.ogg", iface + "/glass_004.ogg");
            cat.UiClickClips = LoadClips(iface + "/click_001.ogg", iface + "/click_002.ogg", ui + "/click1.ogg", ui + "/switch1.ogg");
            cat.ConfirmClips = LoadClips(iface + "/confirmation_001.ogg", iface + "/confirmation_002.ogg", iface + "/confirmation_003.ogg");
            cat.ErrorClips = LoadClips(iface + "/error_001.ogg", iface + "/error_002.ogg");
            cat.CollapseClips = LoadClips(iface + "/scratch_001.ogg", iface + "/scratch_002.ogg", iface + "/scratch_003.ogg");
        }

        private static AudioClip[] LoadClips(params string[] paths)
        {
            var list = new List<AudioClip>();
            foreach (var p in paths)
            {
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                if (c != null) list.Add(c);
            }
            return list.ToArray();
        }

        private static GameObject BakeSingle(string sourcePath, string destPrefabPath, Material mat, float targetWidth, float targetHeight, bool fitByHeight, float yawDeg = 0f)
        {
            var inst = InstantiateNormalized(sourcePath, mat, targetWidth, targetHeight, fitByHeight, yawDeg);
            if (inst == null) return null;
            return SaveAndDestroy(inst, destPrefabPath);
        }

        private static GameObject InstantiateNormalized(string sourcePath, Material mat, float targetWidth, float targetHeight, bool fitByHeight, float yawDeg = 0f)
        {
            var srcAsset = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (srcAsset == null)
            {
                Debug.LogWarning($"[AssetPrefabBaker] Missing source model: {sourcePath}");
                return null;
            }

            var wrapper = new GameObject(Path.GetFileNameWithoutExtension(sourcePath));
            var child = (GameObject)PrefabUtility.InstantiatePrefab(srcAsset);
            if (child == null) child = UnityEngine.Object.Instantiate(srcAsset);
            child.transform.SetParent(wrapper.transform, false);
            if (Mathf.Abs(yawDeg) > 0.01f)
                child.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            var colliders = child.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++) UnityEngine.Object.DestroyImmediate(colliders[i]);

            var renderers = child.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                UnityEngine.Object.DestroyImmediate(wrapper);
                return null;
            }

            Bounds b = renderers[0].bounds;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (mat != null)
                {
                    var mats = new Material[renderers[i].sharedMaterials.Length];
                    for (int m = 0; m < mats.Length; m++) mats[m] = mat;
                    renderers[i].sharedMaterials = mats;
                }
                renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderers[i].receiveShadows = true;
                b.Encapsulate(renderers[i].bounds);
            }

            float horiz = Mathf.Max(b.size.x, b.size.z, 0.001f);
            float vert = Mathf.Max(b.size.y, 0.001f);
            float scale = fitByHeight
                ? targetHeight / vert
                : Mathf.Min(targetWidth / horiz, targetHeight / vert);

            child.transform.localScale *= scale;

            // Recompute bounds after scaling and seat min.y at 0, XZ center at 0
            Bounds sb = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) sb.Encapsulate(renderers[i].bounds);
            child.transform.position += new Vector3(-sb.center.x, -sb.min.y, -sb.center.z);

            return wrapper;
        }

        private static void StripCollider(GameObject go)
        {
            if (go == null) return;
            var cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) UnityEngine.Object.DestroyImmediate(cols[i]);
        }

        private static GameObject SaveAndDestroy(GameObject go, string prefabPath)
        {
            var saved = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return saved;
        }

        private static Sprite CopyAndImportSprite(string srcPath, string destPath, int border)
        {
            if (!File.Exists(srcPath))
            {
                Debug.LogWarning($"[AssetPrefabBaker] Missing UI sprite source: {srcPath}");
                return null;
            }
            if (!File.Exists(destPath))
            {
                File.Copy(srcPath, destPath, true);
                AssetDatabase.ImportAsset(destPath, ImportAssetOptions.ForceSynchronousImport);
            }
            var imp = AssetImporter.GetAtPath(destPath) as TextureImporter;
            if (imp != null)
            {
                bool changed = imp.textureType != TextureImporterType.Sprite
                    || imp.spriteBorder != new Vector4(border, border, border, border)
                    || !imp.alphaIsTransparency;
                if (changed)
                {
                    imp.textureType = TextureImporterType.Sprite;
                    imp.spriteImportMode = SpriteImportMode.Single;
                    imp.spriteBorder = new Vector4(border, border, border, border);
                    imp.alphaIsTransparency = true;
                    imp.mipmapEnabled = false;
                    imp.filterMode = FilterMode.Bilinear;
                    imp.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(destPath);
        }

        private static Texture2D CopyAndImportParticleTex(string srcPath, string destPath)
        {
            if (!File.Exists(srcPath))
            {
                Debug.LogWarning($"[AssetPrefabBaker] Missing particle source: {srcPath}");
                return null;
            }
            if (!File.Exists(destPath))
            {
                File.Copy(srcPath, destPath, true);
                AssetDatabase.ImportAsset(destPath, ImportAssetOptions.ForceSynchronousImport);
            }
            var imp = AssetImporter.GetAtPath(destPath) as TextureImporter;
            if (imp != null && !imp.alphaIsTransparency)
            {
                imp.textureType = TextureImporterType.Default;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(destPath);
        }

        private static Material MakeSandMat(string fileName, Color baseColor, bool useVertCol, Texture2D baseMap, float stripe, float topBoost, float rim, Color emission, float groundShade = 0f)
        {
            var shader = Shader.Find("BeforeTheTide/ToonSand");
            var mat = CreateOrLoadMat(MatDir + "/" + fileName, shader);
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_UseVertexColor", useVertCol ? 1f : 0f);
            mat.SetFloat("_UseBaseMap", baseMap != null ? 1f : 0f);
            mat.SetTexture("_BaseMap", baseMap);
            mat.SetColor("_ShadowTint", new Color(0.72f, 0.56f, 0.37f, 1f));
            mat.SetFloat("_StripeStrength", stripe);
            mat.SetFloat("_TopBoost", topBoost);
            mat.SetFloat("_RimStrength", rim);
            mat.SetColor("_EmissionColor", emission);
            mat.SetFloat("_GroundShade", groundShade);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material MakeWaterMat(string fileName, Color shallow, Color deep, float amp, float speed, float freq, float shimmer, float useVertCol, int queue)
        {
            var shader = Shader.Find("BeforeTheTide/ToonWater");
            var mat = CreateOrLoadMat(MatDir + "/" + fileName, shader);
            mat.SetColor("_BaseColor", shallow);
            mat.SetColor("_DeepColor", deep);
            mat.SetFloat("_WaveAmp", amp);
            mat.SetFloat("_WaveSpeed", speed);
            mat.SetFloat("_WaveFreq", freq);
            mat.SetFloat("_ShimmerStrength", shimmer);
            mat.SetFloat("_UseVertexColor", useVertCol);
            mat.renderQueue = queue;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material MakeParticleMat(string fileName, Texture2D tex, Color tint, bool additive)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            var mat = CreateOrLoadMat(MatDir + "/" + fileName, shader);
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            DrawAfterWater(mat, 50);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>URP recomputes the queue from _QueueOffset (max 50) on reimport, so a bare renderQueue is lost in builds. Water uses 3000 and 3010.</summary>
        private static void DrawAfterWater(Material mat, int offset)
        {
            mat.SetFloat("_QueueOffset", offset);
            mat.renderQueue = 3000 + offset;
        }

        private static Material CreateOrLoadMat(string path, Shader shader)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }
            return mat;
        }

        private static Texture2D LoadTex(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath)?.Replace("\\", "/");
            string name = Path.GetFileName(assetPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
