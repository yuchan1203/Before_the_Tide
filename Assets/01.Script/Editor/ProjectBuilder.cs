using System.Collections.Generic;
using System.IO;
using BeforeTheTide.Audio;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Economy;
using BeforeTheTide.Grid;
using BeforeTheTide.Services;
using BeforeTheTide.UI;
using BeforeTheTide.Visuals;
using BeforeTheTide.Water;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace BeforeTheTide.Editor
{
    public static class ProjectBuilder
    {
        private const string DataRoot = "Assets/03.Data";
        private const string MatRoot = "Assets/04.Image/Materials";
        private const string SceneRoot = "Assets/00.Scene";
        private const string JuaFontPath = "Assets/ThirdParty/TextMesh Pro/Fonts/주아.asset";
        private const string SurvivorFontPath = "Assets/ThirdParty/TextMesh Pro/Fonts/생존자.asset";
        private const string TmpSettingsPath = "Assets/ThirdParty/TextMesh Pro/Resources/TMP Settings.asset";

        [MenuItem("BeforeTheTide/Rebuild All Assets & Scenes")]
        public static string BuildAll()
        {
            EnsureFolder(DataRoot);
            EnsureFolder(DataRoot + "/Buildings");
            EnsureFolder(DataRoot + "/Tools");
            EnsureFolder(DataRoot + "/Helpers");
            EnsureFolder(DataRoot + "/Upgrades");
            EnsureFolder(DataRoot + "/Tides");
            EnsureFolder(MatRoot);

            var jua = ConfigureKoreanFonts();
            var dbAsset = BuildDesignDatabase();
            var supaAsset = CreateOrLoadSO<SupabaseConfigSO>(DataRoot + "/SupabaseConfig.asset", so =>
            {
                so.UseSupabase = false;
                so.SupabaseUrl = "";
                so.AnonKey = "";
                so.TimeoutSeconds = 10f;
            });

            var sandMat = CreateOrUpdateMaterial(MatRoot + "/Mat_ToonSand.mat", "BeforeTheTide/ToonSand", mat =>
            {
                mat.SetColor("_BaseColor", Color.white);
                mat.SetColor("_ShadowTint", new Color(0.72f, 0.57f, 0.38f, 1f));
                mat.SetFloat("_StripeStrength", 0.045f);
            });

            var oceanMat = CreateOrUpdateMaterial(MatRoot + "/Mat_ToonWater_Ocean.mat", "BeforeTheTide/ToonWater", mat =>
            {
                mat.SetColor("_BaseColor", new Color(0.498f, 0.839f, 0.816f, 0.86f));
                mat.SetColor("_DeepColor", new Color(0.184f, 0.561f, 0.659f, 0.96f));
                mat.SetFloat("_WaveAmp", 0.055f);
                mat.SetFloat("_WaveSpeed", 1.5f);
                mat.SetFloat("_WaveFreq", 0.65f);
                mat.SetFloat("_UseVertexColor", 0f);
                mat.renderQueue = 3000;
            });

            var landWaterMat = CreateOrUpdateMaterial(MatRoot + "/Mat_ToonWater_Land.mat", "BeforeTheTide/ToonWater", mat =>
            {
                mat.SetColor("_BaseColor", new Color(0.498f, 0.839f, 0.816f, 0.78f));
                mat.SetColor("_DeepColor", new Color(0.184f, 0.561f, 0.659f, 0.90f));
                mat.SetFloat("_WaveAmp", 0.012f);
                mat.SetFloat("_WaveSpeed", 2.0f);
                mat.SetFloat("_WaveFreq", 1.2f);
                mat.SetFloat("_UseVertexColor", 1f);
                mat.renderQueue = 3010;
            });

            BuildTitleScene(jua, dbAsset, supaAsset, sandMat, oceanMat);
            BuildGameScene(jua, dbAsset, supaAsset, sandMat, oceanMat, landWaterMat);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(SceneRoot + "/TitleScene.unity", true),
                new EditorBuildSettingsScene(SceneRoot + "/GameScene.unity", true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene(SceneRoot + "/GameScene.unity", OpenSceneMode.Single);
            return "BuildAll completed successfully.";
        }

        private static TMP_FontAsset ConfigureKoreanFonts()
        {
            var jua = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(JuaFontPath);
            var survivor = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SurvivorFontPath);

            if (jua != null && survivor != null)
            {
                if (jua.fallbackFontAssetTable == null) jua.fallbackFontAssetTable = new List<TMP_FontAsset>();
                if (!jua.fallbackFontAssetTable.Contains(survivor))
                {
                    jua.fallbackFontAssetTable.Add(survivor);
                    EditorUtility.SetDirty(jua);
                }
            }

            var tmpSettings = AssetDatabase.LoadAssetAtPath<Object>(TmpSettingsPath);
            if (tmpSettings != null && jua != null)
            {
                var so = new SerializedObject(tmpSettings);
                var defProp = so.FindProperty("m_defaultFontAsset");
                if (defProp != null) defProp.objectReferenceValue = jua;
                var fbProp = so.FindProperty("m_fallbackFontAssets");
                if (fbProp != null && survivor != null)
                {
                    fbProp.arraySize = 1;
                    fbProp.GetArrayElementAtIndex(0).objectReferenceValue = survivor;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(tmpSettings);
            }
            return jua;
        }

        private static DesignDatabaseSO BuildDesignDatabase()
        {
            var balance = CreateOrLoadSO<BalanceConfigSO>(DataRoot + "/BalanceConfig.asset", so => so.Data = new BalanceData());

            var buildings = new List<BuildingDefSO>
            {
                MakeBuilding("mound", "모래 더미", 10f, 5, 0, 0, 1f, 1f, 15f, 0.1, 1f, 1, false, true, 0, false, false, false, false, false, 1, "", "가장 싸고 약한 벽", "#E9D5A8", "4"),
                MakeBuilding("tower", "성탑", 15f, 20, 5, 0, 1.7f, 1.5f, 40f, 1.0, 1.8f, 3, true, false, 0, false, false, false, false, true, 1, "", "감탄의 주 원천", "#C8A26E", "5"),
                MakeBuilding("wall", "성벽", 20f, 15, 3, 0, 1f, 1f, 60f, 0.3, 1f, 1, false, true, 0, false, false, false, false, false, 1, "", "탑을 잇는 드래그 벽", "#C8A26E", "6"),
                MakeBuilding("trench", "도랑", -20f, 0, 0, 0, 1f, 1f, 999f, 0.05, 1f, 2, false, true, 8, false, false, false, false, true, 2, "", "파도 물 흡수(+8 모래)", "#9C7B52", "7"),
                MakeBuilding("sandbag", "모래주머니", 15f, 10, 0, 0, 1f, 1f, 30f, 0.0, 1f, 1, false, true, 0, true, false, false, false, false, 3, "unlock_sandbag", "파도 1번 임시 방어", "#D8C9A3", "8"),
                MakeBuilding("seawall", "방파제", 25f, 60, 20, 0, 1.8f, 1.8f, 200f, 0.0, 1f, 2, true, true, 0, false, false, false, false, true, 3, "unlock_seawall", "높이로 파도를 막는 벽", "#B89260", "9"),
                MakeBuilding("flag", "깃발", 0f, 0, 0, 30, 1f, 1f, 999f, 0.0, 1f, 1, false, false, 0, false, true, false, false, false, 4, "unlock_flag", "성탑 감탄 +20%", "#E8483B", "0"),
                MakeBuilding("house", "모래 집", 20f, 150, 40, 0, 1f, 1f, 120f, 5.0, 1f, 1, false, false, 0, false, false, false, false, false, 5, "unlock_house", "구경꾼이 모이는 마을", "#C8A26E", ""),
                MakeBuilding("drain", "배수로", -30f, 0, 0, 120, 1f, 1f, 999f, 0.0, 1f, 1, false, true, 0, false, false, false, true, false, 6, "unlock_drain", "바다 연결 시 초당 8 배수", "#6E7B85", ""),
                MakeBuilding("shell_decor", "조개 장식", 0f, 0, 0, 50, 1f, 1f, 999f, 0.0, 1f, 1, false, false, 0, false, false, true, false, false, 7, "unlock_shell_decor", "주변 3x3 감탄 +10%", "#F6C744", ""),
                MakeBuilding("lighthouse", "등대", 120f, 8000, 1500, 1000, 1f, 1f, 800f, 150.0, 1f, 1, false, false, 0, false, false, false, false, false, 10, "unlock_lighthouse", "밤을 밝히는 랜드마크", "#E8483B", "")
            };

            var tools = new List<ToolDefSO>
            {
                MakeTool("hand", "맨손", ToolKind.Sand, 1, 0, false, false, 0),
                MakeTool("trowel", "모종삽", ToolKind.Sand, 3, 10, false, false, 1),
                MakeTool("toy_shovel", "장난감 삽 (도랑2칸)", ToolKind.Sand, 8, 40, true, false, 2),
                MakeTool("big_shovel", "큰 삽", ToolKind.Sand, 20, 200, true, false, 3),
                MakeTool("wheelbarrow", "손수레", ToolKind.Sand, 60, 1000, true, false, 4),
                MakeTool("two_hands", "두 손", ToolKind.Water, 1, 0, false, false, 0),
                MakeTool("small_bucket", "작은 양동이", ToolKind.Water, 4, 15, false, false, 1),
                MakeTool("big_bucket", "큰 양동이 (탑2층)", ToolKind.Water, 12, 80, false, true, 2),
                MakeTool("watering_can", "물뿌리개 통", ToolKind.Water, 35, 400, false, true, 3),
                MakeTool("icebox", "아이스박스", ToolKind.Water, 100, 2000, false, true, 4)
            };

            var helpers = new List<HelperDefSO>
            {
                MakeHelper("brother", "동생", HelperRole.SandPerSec, 0.6, 8, 0, 1, "모래 +0.6/초", "#F6C744"),
                MakeHelper("friend", "친구", HelperRole.WaterPerSec, 0.3, 20, 0, 1, "물 +0.3/초", "#5BBCC4"),
                MakeHelper("cousin", "사촌 언니", HelperRole.RepairHpPerSec, 3.0, 150, 0, 3, "자동 수리 3/초", "#E68AC3"),
                MakeHelper("dad", "아빠", HelperRole.SandPerSec, 6.0, 600, 0, 6, "모래 +6/초", "#3E7BB6"),
                MakeHelper("grandma", "할머니", HelperRole.NewBuildHpBonusPercent, 15.0, 1500, 5, 8, "신축 내구 +15%", "#E8483B")
            };

            var upgrades = new List<UpgradeDefSO>
            {
                // Broaden
                MakeUpgrade("long_ebb", UpgradeBranch.Broaden, "긴 썰물", "밀물 시계 +1.5분", 4, 1.6f, null, 10, 1, "", 0, 0, false, UpgradeEffectType.LongEbb, 90f),
                MakeUpgrade("early_start", UpgradeBranch.Broaden, "일찍 일어나기", "시작 모래/물 2배 증가", 3, 2.0f, null, 8, 1, "", 0, 0, false, UpgradeEffectType.EarlyStart, 1f),
                MakeUpgrade("strong_hands", UpgradeBranch.Broaden, "튼튼한 손", "클릭 퍼기·물 긷기 x1.5", 3, 1.8f, null, 10, 1, "", 0, 0, false, UpgradeEffectType.StrongHands, 1.5f),
                MakeUpgrade("neighbor_friends", UpgradeBranch.Broaden, "동네 친구들", "시작 시 동생·친구 +1명", 6, 1.8f, null, 5, 2, "", 0, 0, false, UpgradeEffectType.NeighborFriends, 1f),
                MakeUpgrade("beach_expand", UpgradeBranch.Broaden, "해변 넓히기", "해변 A→B→C→D 확장", 5, 1f, new[] { 5, 30, 120, 400 }, 3, 1, "", 0, 0, false, UpgradeEffectType.BeachExpand, 1f),
                // Heighten
                MakeUpgrade("foundation", UpgradeBranch.Heighten, "기초 다지기", "성탑·방파제 최대 층 +1", 5, 2.2f, null, 6, 1, "", 0, 0, false, UpgradeEffectType.Foundation, 1f),
                MakeUpgrade("wet_sand_secret", UpgradeBranch.Heighten, "젖은 모래 비법", "모든 구조물 내구도 x1.25", 4, 1.9f, null, 8, 1, "", 0, 0, false, UpgradeEffectType.WetSandSecret, 1.25f),
                MakeUpgrade("spectator_rumor", UpgradeBranch.Heighten, "구경꾼 소문", "감탄 합계 x1.3", 6, 1.9f, null, 8, 1, "", 0, 3, false, UpgradeEffectType.SpectatorRumor, 1.3f),
                MakeUpgrade("unlock_house", UpgradeBranch.Heighten, "모래 집 해금", "모래 집 건설 가능", 15, 1f, null, 1, 1, "", 1, 0, false, UpgradeEffectType.UnlockBuilding, 1f, "house"),
                MakeUpgrade("unlock_flag", UpgradeBranch.Heighten, "깃발 해금", "성탑 깃발(+20%) 해금", 8, 1f, null, 1, 1, "", 0, 0, false, UpgradeEffectType.UnlockBuilding, 1f, "flag"),
                MakeUpgrade("unlock_shell_decor", UpgradeBranch.Heighten, "조개 장식 해금", "3x3 감탄 장식 해금", 40, 1f, null, 1, 1, "unlock_flag", 0, 0, false, UpgradeEffectType.UnlockBuilding, 1f, "shell_decor"),
                MakeUpgrade("unlock_lighthouse", UpgradeBranch.Heighten, "등대 해금", "해변 도시 등대 해금", 300, 1f, null, 1, 1, "", 3, 0, false, UpgradeEffectType.UnlockBuilding, 1f, "lighthouse"),
                // Defend
                MakeUpgrade("read_sea", UpgradeBranch.Defend, "바다 읽기", "Lv1 예고선 · Lv2 수치", 3, 1f, new[] { 3, 12 }, 2, 1, "", 0, 0, false, UpgradeEffectType.ReadSea, 1f),
                MakeUpgrade("unlock_sandbag", UpgradeBranch.Defend, "모래주머니 해금", "임시 방어 모래주머니", 6, 1f, null, 1, 1, "", 0, 0, false, UpgradeEffectType.UnlockBuilding, 1f, "sandbag"),
                MakeUpgrade("unlock_seawall", UpgradeBranch.Defend, "방파제 해금", "영구 방어 방파제 해금", 10, 1f, null, 1, 1, "", 0, 0, false, UpgradeEffectType.UnlockBuilding, 1f, "seawall"),
                MakeUpgrade("unlock_drain", UpgradeBranch.Defend, "배수로 해금", "물웅덩이 고속 배수", 25, 1f, null, 1, 1, "unlock_seawall", 0, 0, false, UpgradeEffectType.UnlockBuilding, 1f, "drain"),
                MakeUpgrade("shell_eye", UpgradeBranch.Defend, "조개 눈썰미", "파도 조개 드롭 +50%", 5, 1.8f, null, 5, 1, "", 0, 0, false, UpgradeEffectType.ShellEye, 0.5f),
                MakeUpgrade("sea_glass_lens", UpgradeBranch.Defend, "바다유리 돋보기", "정산 바다유리 +10%", 10, 2.0f, null, 5, 4, "", 0, 0, false, UpgradeEffectType.SeaGlassLens, 0.1f),
                // Ending
                MakeUpgrade("prepare_great_tide", UpgradeBranch.Ending, "대조수 준비", "마지막 12판(대조수) 열기", 0, 1f, null, 1, 1, "", 3, 0, true, UpgradeEffectType.PrepareGreatTide, 1f)
            };

            var tides = new List<TideDefSO>
            {
                MakeTide(1, "1번째 밀물", "퍼기·더미·성탑·성벽", "#C9E8F6", "#FFF5DE", "#DCEAF0", 42f, -30f, 1.85f, 20, false),
                MakeTide(2, "2번째 밀물", "도랑 파기 해금!", "#BFE3F4", "#FFF3D6", "#D9E8EF", 44f, -26f, 1.90f, 30, false),
                MakeTide(3, "3번째 밀물", "방파제·모래주머니·사촌 언니", "#B0DDF4", "#FFF2CE", "#D4E6F0", 48f, -22f, 1.95f, 45, false),
                MakeTide(4, "4번째 밀물", "깃발·바다 읽기", "#A2D8F2", "#FFF8DF", "#D3E7F2", 52f, -18f, 2.00f, 70, false),
                MakeTide(5, "5번째 밀물", "모래 집과 마을", "#99D4F2", "#FFFBE8", "#D6E9F4", 56f, -12f, 2.05f, 100, false),
                MakeTide(6, "6번째 밀물", "아빠 일꾼·배수로", "#8FD0F0", "#FFFFFF", "#D8ECF6", 60f, -6f, 2.10f, 140, false),
                MakeTide(7, "7번째 밀물", "조개 장식", "#99CEF0", "#FFF8E4", "#DBEAF0", 54f, 8f, 2.05f, 190, false),
                MakeTide(8, "8번째 밀물", "할머니와 오후의 햇살", "#B8D3E6", "#FFE8BF", "#DFD8CC", 44f, 22f, 1.95f, 250, false),
                MakeTide(9, "9번째 밀물", "해변 D 모래 도시", "#E5B698", "#FFD19C", "#D5BFAF", 34f, 36f, 1.85f, 320, false),
                MakeTide(10, "10번째 밀물", "등대 건설 해금", "#EA9E80", "#FFBA82", "#C9A6A0", 26f, 46f, 1.75f, 400, false),
                MakeTide(11, "11번째 밀물", "노을과 대조수 예고", "#B87A96", "#FF9A68", "#A08098", 18f, 56f, 1.55f, 480, false),
                MakeTide(12, "12번째 대조수", "마지막 대조수와 엔딩!", "#34406B", "#FFAB73", "#5B6488", 16f, 64f, 1.25f, 0, true)
            };

            var tips = CreateOrLoadSO<TipCatalogSO>(DataRoot + "/Tips.asset", so =>
            {
                so.Tips = new List<TipData>
                {
                    new TipData { Id = "t1", Text = "할머니 비법은 물 1 : 모래 8, 과학자는 1 : 100이래요!" },
                    new TipData { Id = "t2", Text = "방파제는 파도의 높이를 막고, 도랑은 물의 양을 받아내요." },
                    new TipData { Id = "t3", Text = "바다 가까이 지으면 물값이 싸지만 파도가 더 세게 쳐요." },
                    new TipData { Id = "t4", Text = "성벽과 방파제는 드래그로 쭉 이어서 그릴 수 있어요." },
                    new TipData { Id = "t5", Text = "무너진 모래 자리에 다시 지으면 비용이 반값이에요." },
                    new TipData { Id = "t6", Text = "도랑에 물이 차 있으면 다음 파도를 받을 자리가 줄어요." },
                    new TipData { Id = "t7", Text = "파도가 지나간 뒤 반짝이는 조개를 클릭해 보세요." },
                    new TipData { Id = "t8", Text = "Shift + 클릭으로 일꾼을 10명씩 한 번에 부를 수 있어요." }
                };
            });

            return CreateOrLoadSO<DesignDatabaseSO>(DataRoot + "/DesignDatabase.asset", so =>
            {
                so.BalanceConfig = balance;
                so.Buildings = buildings;
                so.Tools = tools;
                so.Helpers = helpers;
                so.Upgrades = upgrades;
                so.Tides = tides;
                so.TipCatalog = tips;
            });
        }

        private static void BuildTitleScene(TMP_FontAsset font, DesignDatabaseSO db, SupabaseConfigSO supa, Material sandMat, Material oceanMat)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.76f, 0.90f, 0.96f);
            cam.orthographic = true;
            cam.orthographicSize = 4.5f;
            camGo.transform.position = new Vector3(0f, 6.2f, -6.5f);
            camGo.transform.rotation = Quaternion.Euler(36f, 0f, 0f);

            var lightGo = new GameObject("Directional Light", typeof(Light));
            var light = lightGo.GetComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.87f);
            light.intensity = 1.9f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(46f, -28f, 0f);

            var diorama = new GameObject("TitleDiorama");

            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            _ = es;

            var ctrlGo = new GameObject("TitleController", typeof(TitleSceneController));
            var ctrl = ctrlGo.GetComponent<TitleSceneController>();
            ctrl.DefaultFont = font;
            ctrl.DatabaseAsset = db;
            ctrl.SupabaseConfig = supa;
            ctrl.ToonSandMaterial = sandMat;
            ctrl.OceanWaterMaterial = oceanMat;
            ctrl.DioramaRoot = diorama.transform;

            EditorSceneManager.SaveScene(scene, SceneRoot + "/TitleScene.unity");
        }

        private static void BuildGameScene(TMP_FontAsset font, DesignDatabaseSO db, SupabaseConfigSO supa, Material sandMat, Material oceanMat, Material landWaterMat)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(CameraRig));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.79f, 0.91f, 0.96f);
            cam.orthographic = true;
            cam.orthographicSize = 4.8f;

            var lightGo = new GameObject("Directional Light", typeof(Light), typeof(SkyAndLightingController));
            var light = lightGo.GetComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.87f);
            light.intensity = 1.85f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(44f, -30f, 0f);

            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            _ = es;

            var terrainGo = new GameObject("TerrainMesh", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider), typeof(TerrainMeshBuilder));
            var oceanGo = new GameObject("OceanWater", typeof(MeshFilter), typeof(MeshRenderer));
            var landWaterGo = new GameObject("LandWater", typeof(MeshFilter), typeof(MeshRenderer));
            var structuresRoot = new GameObject("StructuresRoot");
            var agentsRoot = new GameObject("AgentsRoot");
            var shellsRoot = new GameObject("ShellDropsRoot");
            var propsRoot = new GameObject("PropsRoot");
            var previewGo = new GameObject("PlacementPreview", typeof(PlacementPreview));
            var audioGo = new GameObject("AudioManager", typeof(AudioManager));
            var hudGo = new GameObject("GameHud", typeof(GameUiController));

            var gmGo = new GameObject("GameManager",
                typeof(GameManager),
                typeof(GridInput),
                typeof(TideClock),
                typeof(WaveDirector),
                typeof(WaterMeshRenderer),
                typeof(AppealSystem),
                typeof(HelperSystem),
                typeof(StructureViewManager),
                typeof(AgentVisualManager));

            var gm = gmGo.GetComponent<GameManager>();
            gm.DatabaseAsset = db;
            gm.SupabaseConfig = supa;
            gm.DefaultFont = font;
            gm.ToonSandMaterial = sandMat;
            gm.OceanWaterMaterial = oceanMat;
            gm.LandWaterMaterial = landWaterMat;
            gm.TerrainBuilder = terrainGo.GetComponent<TerrainMeshBuilder>();
            gm.CameraRig = camGo.GetComponent<CameraRig>();
            gm.GridInput = gmGo.GetComponent<GridInput>();
            gm.TideClock = gmGo.GetComponent<TideClock>();
            gm.WaveDirector = gmGo.GetComponent<WaveDirector>();
            gm.WaterRenderer = gmGo.GetComponent<WaterMeshRenderer>();
            gm.AppealSystem = gmGo.GetComponent<AppealSystem>();
            gm.HelperSystem = gmGo.GetComponent<HelperSystem>();
            gm.StructureViews = gmGo.GetComponent<StructureViewManager>();
            gm.PlacementPreview = previewGo.GetComponent<PlacementPreview>();
            gm.AgentViews = gmGo.GetComponent<AgentVisualManager>();
            gm.SkyController = lightGo.GetComponent<SkyAndLightingController>();
            gm.AudioManager = audioGo.GetComponent<AudioManager>();
            gm.HudController = hudGo.GetComponent<GameUiController>();
            gm.OceanTransform = oceanGo.transform;
            gm.LandWaterFilter = landWaterGo.GetComponent<MeshFilter>();
            gm.StructuresRoot = structuresRoot.transform;
            gm.AgentsRoot = agentsRoot.transform;
            gm.ShellDropsRoot = shellsRoot.transform;
            gm.PropsRoot = propsRoot.transform;
            gm.SunLight = light;

            EditorSceneManager.SaveScene(scene, SceneRoot + "/GameScene.unity");
        }

        private static BuildingDefSO MakeBuilding(string id, string name, float height, double sand, double water, double shell, float sG, float wG, float hp, double appeal, float aG, int maxLv, bool fScale, bool drag, double digReward, bool temp, bool flag, bool decor, bool drain, bool stackable, int unlockTide, string unlockUpg, string role, string tint, string hotkey)
        {
            return CreateOrLoadSO<BuildingDefSO>($"{DataRoot}/Buildings/{id}.asset", so =>
            {
                so.Data = new BuildingData
                {
                    Id = id, DisplayName = name, HeightPerLevelCm = height,
                    BaseSandCost = sand, BaseWaterCost = water, BaseShellCost = shell,
                    SandCostGrowth = sG, WaterCostGrowth = wG, HpPerLevel = hp,
                    AppealBase = appeal, AppealGrowth = aG, BaseMaxLevel = maxLv,
                    FoundationScalesMaxLevel = fScale, IsDraggable = drag, DigSandReward = digReward,
                    IsOneWaveTemporary = temp, IsFlagAttachment = flag, IsShellDecor = decor,
                    IsDrain = drain, IsStackable = stackable, UnlockTide = unlockTide,
                    UnlockUpgradeId = unlockUpg, RoleSummary = role, TintHex = tint, HotkeyLabel = hotkey
                };
            });
        }

        private static ToolDefSO MakeTool(string id, string name, ToolKind kind, double power, double shellCost, bool trench2, bool tower2, int tier)
        {
            return CreateOrLoadSO<ToolDefSO>($"{DataRoot}/Tools/{id}.asset", so =>
            {
                so.Data = new ToolData { Id = id, DisplayName = name, Kind = kind, Power = power, ShellCost = shellCost, TrenchDoubleCell = trench2, TowerDoubleFloor = tower2, TierIndex = tier };
            });
        }

        private static HelperDefSO MakeHelper(string id, string name, HelperRole role, double val, double cost, int max, int unlockTide, string desc, string hex)
        {
            return CreateOrLoadSO<HelperDefSO>($"{DataRoot}/Helpers/{id}.asset", so =>
            {
                so.Data = new HelperData { Id = id, DisplayName = name, Role = role, ValuePerUnit = val, BaseShellCost = cost, CostGrowth = 1.15f, MaxCount = max, UnlockTide = unlockTide, Description = desc, ShirtHex = hex };
            });
        }

        private static UpgradeDefSO MakeUpgrade(string id, UpgradeBranch branch, string name, string desc, int baseCost, float growth, int[] fixedCosts, int maxLv, int minTide, string reqUpg, int reqBeach, int reqFloor, bool reqLh, UpgradeEffectType eff, float effVal, string targetId = "")
        {
            return CreateOrLoadSO<UpgradeDefSO>($"{DataRoot}/Upgrades/{id}.asset", so =>
            {
                so.Data = new UpgradeData
                {
                    Id = id, Branch = branch, DisplayName = name, Description = desc,
                    BaseCost = baseCost, CostGrowth = growth, FixedCosts = fixedCosts, MaxLevel = maxLv,
                    MinTide = minTide, RequiresUpgradeId = reqUpg, RequiresBeachLevel = reqBeach,
                    RequiresTowerFloor = reqFloor, RequiresLighthouseBuilt = reqLh,
                    EffectType = eff, EffectValue = effVal, TargetId = targetId
                };
            });
        }

        private static TideDefSO MakeTide(int num, string title, string unlock, string skyHex, string sunHex, string ambHex, float pitch, float yaw, float intensity, int targetGlass, bool night)
        {
            return CreateOrLoadSO<TideDefSO>($"{DataRoot}/Tides/Tide_{num:00}.asset", so =>
            {
                so.Data = new TideData
                {
                    TideNumber = num, Title = title, UnlockSummary = unlock,
                    SkyColorHex = skyHex, SunColorHex = sunHex, AmbientColorHex = ambHex,
                    SunPitch = pitch, SunYaw = yaw, SunIntensity = intensity,
                    TargetSeaGlass = targetGlass, IsNightFinale = night
                };
            });
        }

        private static T CreateOrLoadSO<T>(string path, System.Action<T> init) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                if (File.Exists(path))
                {
                    AssetDatabase.DeleteAsset(path);
                }
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            init?.Invoke(asset);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static Material CreateOrUpdateMaterial(string path, string shaderName, System.Action<Material> init)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogWarning($"Shader not found: {shaderName}, falling back to URP/Lit");
                shader = Shader.Find("Universal Render Pipeline/Lit");
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            init?.Invoke(mat);
            EditorUtility.SetDirty(mat);
            return mat;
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
