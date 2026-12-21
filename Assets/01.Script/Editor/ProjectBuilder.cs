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
            var catalog = AssetPrefabBaker.BakeAll();
            var dbAsset = BuildDesignDatabase();
            var supaAsset = CreateOrLoadSO<SupabaseConfigSO>(DataRoot + "/SupabaseConfig.asset", so =>
            {
                so.UseSupabase = false;
                so.SupabaseUrl = "";
                so.AnonKey = "";
                so.TimeoutSeconds = 10f;
            });

            var sandMat = catalog.TerrainSandMat;
            var oceanMat = catalog.OceanWaterMat;
            var landWaterMat = catalog.LandWaterMat;

            BuildTitleScene(jua, dbAsset, catalog, supaAsset, sandMat, oceanMat);
            BuildGameScene(jua, dbAsset, catalog, supaAsset, sandMat, oceanMat, landWaterMat);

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
            ClearFolderAssets(DataRoot + "/Upgrades");
            ClearFolderAssets(DataRoot + "/Tides");

            var balance = CreateOrLoadSO<BalanceConfigSO>(DataRoot + "/BalanceConfig.asset", so => so.Data = new BalanceData());

            var buildings = new List<BuildingDefSO>
            {
                MakeBuilding("mound", "모래 더미", 12f, 5, 0, 0, 1f, 1f, 20f, 0.1, 1f, 1, false, true, 0, false, false, false, false, false, 1, "", "가장 싸고 약한 벽", "#E9D5A8", ""),
                MakeBuilding("wall", "성벽", 20f, 15, 3, 0, 1f, 1f, 65f, 0.3, 1f, 1, false, true, 0, false, false, false, false, false, 1, "unlock_water_wall", "오토타일 성벽", "#C8A26E", ""),
                MakeBuilding("tower", "성탑", 15f, 20, 5, 0, 1.7f, 1.5f, 45f, 1.0, 1.8f, 3, true, false, 0, false, false, false, false, true, 1, "unlock_tower", "감탄의 주 원천", "#C8A26E", ""),
                MakeBuilding("sand_gate", "성문", 25f, 35, 10, 0, 1f, 1f, 100f, 1.5, 1f, 1, false, false, 0, false, false, false, false, false, 1, "unlock_gate", "인접 탑과 벽 감탄 +40%", "#F0CD7B", ""),
                MakeBuilding("trench", "도랑", -20f, 0, 0, 0, 1f, 1f, 999f, 0.05, 1f, 2, false, true, 8, false, false, false, false, true, 1, "unlock_trench", "파도 물 흡수(+모래)", "#9C7B52", ""),
                MakeBuilding("sandbag", "모래주머니", 15f, 10, 0, 0, 1f, 1f, 34f, 0.0, 1f, 1, false, true, 0, true, false, false, false, false, 1, "unlock_sandbag", "파도 1번 임시 방어", "#D8C9A3", ""),
                MakeBuilding("seawall", "방파제", 25f, 60, 20, 0, 1.8f, 1.8f, 210f, 0.0, 1f, 2, true, true, 0, false, false, false, false, true, 1, "unlock_seawall", "높이로 파도를 막는 벽", "#B89260", ""),
                MakeBuilding("pier", "나무 부두", 12f, 45, 0, 35, 1f, 1f, 160f, 0.8, 1f, 1, false, true, 0, false, false, false, false, false, 1, "unlock_pier", "뒤쪽 3칸 피해 -35%", "#8C5E3C", ""),
                MakeBuilding("flag", "깃발", 0f, 0, 0, 30, 1f, 1f, 999f, 0.0, 1f, 1, false, false, 0, false, true, false, false, false, 1, "unlock_flag", "성탑 감탄 +20%", "#E8483B", ""),
                MakeBuilding("house", "해변 캠프", 20f, 150, 40, 0, 1f, 1f, 130f, 5.0, 1f, 1, false, false, 0, false, false, false, false, false, 1, "unlock_house", "파라솔과 텐트 휴양지", "#C8A26E", ""),
                MakeBuilding("drain", "배수로", -30f, 0, 0, 120, 1f, 1f, 999f, 0.0, 1f, 1, false, true, 0, false, false, false, true, false, 1, "unlock_drain", "바다 연결 시 초당 8 배수", "#6E7B85", ""),
                MakeBuilding("shell_decor", "보물 장식", 0f, 0, 0, 50, 1f, 1f, 999f, 0.0, 1f, 1, false, false, 0, false, false, true, false, false, 1, "unlock_shell_decor", "주변 3x3 감탄 +10%", "#F6C744", ""),
                MakeBuilding("lighthouse", "대등대", 120f, 8000, 1500, 1000, 1f, 1f, 900f, 150.0, 1f, 1, false, false, 0, false, false, false, false, false, 1, "unlock_lighthouse", "반경 4칸 피해 -40%!", "#E8483B", "")
            };

            var tools = new List<ToolDefSO>
            {
                MakeTool("hand", "맨손", ToolKind.Sand, 1, 0, false, false, 0),
                MakeTool("trowel", "모종삽", ToolKind.Sand, 3, 10, false, false, 1),
                MakeTool("toy_shovel", "장난감 삽", ToolKind.Sand, 8, 40, true, false, 2),
                MakeTool("big_shovel", "큰 삽", ToolKind.Sand, 20, 200, true, false, 3),
                MakeTool("wheelbarrow", "손수레", ToolKind.Sand, 60, 1000, true, false, 4),
                MakeTool("two_hands", "두 손", ToolKind.Water, 1, 0, false, false, 0),
                MakeTool("small_bucket", "작은 양동이", ToolKind.Water, 4, 15, false, false, 1),
                MakeTool("big_bucket", "큰 양동이", ToolKind.Water, 12, 80, false, true, 2),
                MakeTool("watering_can", "물뿌리개 통", ToolKind.Water, 35, 400, false, true, 3),
                MakeTool("icebox", "아이스박스", ToolKind.Water, 100, 2000, false, true, 4)
            };

            var helpers = new List<HelperDefSO>
            {
                MakeHelper("brother", "동생", HelperRole.SandPerSec, 0.6, 8, 0, 1, "모래 +0.6/초", "#F6C744"),
                MakeHelper("friend", "친구", HelperRole.WaterPerSec, 0.3, 20, 0, 1, "물 +0.3/초", "#5BBCC4"),
                MakeHelper("cousin", "사촌 언니", HelperRole.RepairHpPerSec, 3.0, 150, 0, 5, "자동 수리 3/초", "#E68AC3"),
                MakeHelper("dad", "아빠", HelperRole.SandPerSec, 6.0, 600, 0, 15, "모래 +6/초", "#3E7BB6"),
                MakeHelper("grandma", "할머니", HelperRole.NewBuildHpBonusPercent, 15.0, 1500, 5, 25, "신축 내구 +15%", "#E8483B")
            };

            // 39-node radial 2D skill tree: Root -> 4 branches (Build / Gather / Defend / Explore)
            var upgrades = new List<UpgradeDefSO>
            {
                // Root
                MakeNode("core_seed", UpgradeBranch.Root, "본성의 씨앗", "4갈래 스킬 트리와 연구 개방", 3, 1f, null, 1, 1, "", 0, 0, UpgradeEffectType.UnlockAction, 1f, true, 0f, 0f, "[시작]"),

                // Branch 1: Build (UP: +Y)
                MakeNode("unlock_water_wall", UpgradeBranch.Build, "물 긷기 & 성벽", "물 자원과 성벽 건설 해금", 4, 1f, null, 1, 1, "core_seed", 0, 0, UpgradeEffectType.UnlockBuilding, 1f, true, 0f, 108f, "[행동]", "wall"),
                MakeNode("unlock_tower", UpgradeBranch.Build, "성탑", "높이 쌓는 감탄의 주 원천", 8, 1f, null, 1, 1, "unlock_water_wall", 0, 0, UpgradeEffectType.UnlockBuilding, 1f, true, -155f, 202f, "[행동]", "tower"),
                MakeNode("unlock_gate", UpgradeBranch.Build, "성문", "인접 탑과 벽 감탄 +40%", 18, 1f, null, 1, 1, "unlock_water_wall", 0, 0, UpgradeEffectType.UnlockBuilding, 1f, true, 155f, 202f, "[행동]", "sand_gate"),
                MakeNode("wet_sand_secret", UpgradeBranch.Build, "젖은 모래 비법", "모든 구조물 내구도 x1.25", 5, 1.85f, null, 8, 1, "unlock_water_wall", 0, 0, UpgradeEffectType.WetSandSecret, 1.25f, false, 0f, 295f, "[강화]"),
                MakeNode("foundation", UpgradeBranch.Build, "기초 다지기", "성탑과 방파제 최대 층 +1", 7, 2.1f, null, 6, 1, "unlock_tower", 0, 0, UpgradeEffectType.Foundation, 1f, false, -265f, 305f, "[강화]"),
                MakeNode("unlock_flag", UpgradeBranch.Build, "깃발 꽂기", "성탑 감탄 +20% 부착", 14, 1f, null, 1, 1, "unlock_tower", 0, 0, UpgradeEffectType.UnlockBuilding, 1f, true, -130f, 392f, "[행동]", "flag"),
                MakeNode("unlock_house", UpgradeBranch.Build, "해변 캠프", "휴양지 감탄 +5/초", 28, 1f, null, 1, 1, "unlock_gate", 1, 0, UpgradeEffectType.UnlockBuilding, 1f, true, 185f, 345f, "[행동]", "house"),
                MakeNode("unlock_shell_decor", UpgradeBranch.Build, "보물 장식", "주변 3x3 감탄 +10%", 42, 1f, null, 1, 1, "unlock_flag", 2, 0, UpgradeEffectType.UnlockBuilding, 1f, true, -130f, 488f, "[행동]", "shell_decor"),
                MakeNode("unlock_lighthouse", UpgradeBranch.Build, "대등대", "반경 4칸 파도 피해 -40%", 220, 1f, null, 1, 1, "unlock_shell_decor", 3, 0, UpgradeEffectType.UnlockBuilding, 1f, true, 25f, 558f, "[행동]", "lighthouse"),

                // Branch 2: Gather (LEFT: -X)
                MakeNode("strong_hands", UpgradeBranch.Gather, "튼튼한 손", "모래/물 클릭량 x1.5", 4, 1.75f, null, 10, 1, "core_seed", 0, 0, UpgradeEffectType.StrongHands, 1.5f, false, -190f, 0f, "[강화]"),
                MakeNode("unlock_hold_dig", UpgradeBranch.Gather, "연속 모래 퍼기", "마우스 홀드로 연속 채집", 6, 1f, null, 1, 1, "strong_hands", 0, 0, UpgradeEffectType.UnlockAction, 1f, true, -365f, 82f, "[행동]"),
                MakeNode("unlock_drag_build", UpgradeBranch.Gather, "드래그 건설", "성벽과 도랑을 드래그로 시공", 9, 1f, null, 1, 1, "strong_hands", 0, 0, UpgradeEffectType.UnlockAction, 1f, true, -365f, -82f, "[행동]"),
                MakeNode("early_start", UpgradeBranch.Gather, "일찍 일어나기", "시작 모래/물 지원 증가", 4, 1.85f, null, 8, 1, "unlock_hold_dig", 0, 0, UpgradeEffectType.EarlyStart, 1f, false, -535f, 152f, "[강화]"),
                MakeNode("unlock_helpers", UpgradeBranch.Gather, "일꾼 부르기", "우측 접이식 일꾼 위젯 해금", 10, 1f, null, 1, 1, "unlock_hold_dig", 0, 0, UpgradeEffectType.UnlockAction, 1f, true, -545f, 0f, "[행동]"),
                MakeNode("neighbor_friends", UpgradeBranch.Gather, "동네 친구들", "시작 시 동생/친구 +1명", 12, 1.8f, null, 5, 1, "unlock_helpers", 0, 0, UpgradeEffectType.NeighborFriends, 1f, false, -715f, 76f, "[강화]"),
                MakeNode("spectator_rumor", UpgradeBranch.Gather, "구경꾼 소문", "총 감탄 합계 x1.3", 12, 1.9f, null, 8, 1, "unlock_helpers", 0, 2, UpgradeEffectType.SpectatorRumor, 1.3f, false, -715f, -66f, "[강화]"),
                MakeNode("unlock_equipment", UpgradeBranch.Gather, "장비 상점", "삽과 양동이 상위 장비 해금", 14, 1f, null, 1, 1, "unlock_drag_build", 0, 0, UpgradeEffectType.UnlockAction, 1f, true, -545f, -152f, "[행동]"),
                MakeNode("skill_rapid_tamp", UpgradeBranch.Gather, "빠른 다지기 [Z]", "전체 45% 수리 + 5초 피해 50% 감소", 16, 1f, null, 1, 1, "unlock_drag_build", 0, 0, UpgradeEffectType.UnlockActiveSkill, 1f, true, -360f, -196f, "[스킬]"),

                // Branch 3: Defend (RIGHT: +X)
                MakeNode("core_shield", UpgradeBranch.Defend, "본성 방패", "본성 최대 HP x1.3", 4, 1.8f, null, 8, 1, "core_seed", 0, 0, UpgradeEffectType.CoreShield, 1.3f, false, 190f, 0f, "[강화]"),
                MakeNode("unlock_trench", UpgradeBranch.Defend, "도랑 파기", "파도 물 흡수 + 모래 환급", 7, 1f, null, 1, 1, "core_shield", 0, 0, UpgradeEffectType.UnlockBuilding, 1f, true, 365f, 82f, "[행동]", "trench"),
                MakeNode("unlock_sandbag", UpgradeBranch.Defend, "모래주머니", "값싼 임시 방어벽", 9, 1f, null, 1, 1, "core_shield", 0, 0, UpgradeEffectType.UnlockBuilding, 1f, true, 365f, -82f, "[행동]", "sandbag"),
                MakeNode("long_ebb", UpgradeBranch.Defend, "긴 썰물", "파도 간격 +2.5초 증가", 8, 1.7f, null, 8, 1, "unlock_trench", 0, 0, UpgradeEffectType.LongEbb, 2.5f, false, 365f, 200f, "[강화]"),
                MakeNode("deep_trench", UpgradeBranch.Defend, "깊은 도랑", "도랑 깊이/모래 환급 증가", 8, 1.85f, null, 5, 1, "unlock_trench", 0, 0, UpgradeEffectType.DeepTrench, 1f, false, 535f, 152f, "[강화]"),
                MakeNode("unlock_seawall", UpgradeBranch.Defend, "방파제", "높이로 파도를 막는 단단한 벽", 16, 1f, null, 1, 1, "unlock_trench", 0, 0, UpgradeEffectType.UnlockBuilding, 1f, true, 545f, 0f, "[행동]", "seawall"),
                MakeNode("unlock_drain", UpgradeBranch.Defend, "배수로", "바다 연결 시 고속 배수", 28, 1f, null, 1, 1, "unlock_seawall", 1, 0, UpgradeEffectType.UnlockBuilding, 1f, true, 715f, 76f, "[행동]", "drain"),
                MakeNode("fast_drain", UpgradeBranch.Defend, "빠른 물길", "배수/스며들기 속도 +35%", 14, 1.9f, null, 5, 1, "unlock_drain", 0, 0, UpgradeEffectType.FastDrain, 0.35f, false, 715f, -64f, "[강화]"),
                MakeNode("unlock_pier", UpgradeBranch.Defend, "나무 부두", "뒤쪽 3칸 피해 -35%", 18, 1f, null, 1, 1, "unlock_sandbag", 0, 0, UpgradeEffectType.UnlockBuilding, 1f, true, 545f, -152f, "[행동]", "pier"),
                MakeNode("strong_wall", UpgradeBranch.Defend, "단단한 성벽", "모든 파도 피해 -6%", 10, 1.85f, null, 6, 1, "unlock_sandbag", 0, 0, UpgradeEffectType.StrongWall, 0.06f, false, 365f, -196f, "[강화]"),

                // Branch 4: Explore (DOWN: -Y)
                MakeNode("unlock_shells", UpgradeBranch.Explore, "조개 줍기", "파도 뒤 조개와 표류병 해금", 5, 1f, null, 1, 1, "core_seed", 0, 0, UpgradeEffectType.UnlockAction, 1f, true, 0f, -108f, "[행동]"),
                MakeNode("unlock_sweep", UpgradeBranch.Explore, "자석 쓸어담기", "커서 이동으로 조개 자동 수집", 8, 1f, null, 1, 1, "unlock_shells", 0, 0, UpgradeEffectType.UnlockAction, 1f, true, -155f, -206f, "[행동]"),
                MakeNode("shell_eye", UpgradeBranch.Explore, "조개 눈썰미", "파도 조개 드롭 +50%", 7, 1.8f, null, 5, 1, "unlock_shells", 0, 0, UpgradeEffectType.ShellEye, 0.5f, false, 155f, -206f, "[강화]"),
                MakeNode("sweep_radius", UpgradeBranch.Explore, "넓은 손길", "쓸어담기 반경 +1칸", 14, 2.0f, null, 2, 1, "unlock_sweep", 0, 0, UpgradeEffectType.SweepRadius, 1f, false, -195f, -315f, "[강화]"),
                MakeNode("unlock_fever", UpgradeBranch.Explore, "피버 타임", "10초 동안 모든 생산 x2", 16, 1f, null, 1, 1, "unlock_shells", 0, 0, UpgradeEffectType.UnlockAction, 1f, true, 0f, -305f, "[행동]"),
                MakeNode("skill_wave_breaker", UpgradeBranch.Explore, "파도 가르개 [X]", "현재/다음 파도 위력 40% 약화", 20, 1f, null, 1, 1, "shell_eye", 0, 0, UpgradeEffectType.UnlockActiveSkill, 1f, true, 195f, -315f, "[스킬]"),
                MakeNode("read_sea", UpgradeBranch.Explore, "바다 읽기", "Lv1 예고선 / Lv2 위험 등급", 10, 1f, new[] { 10, 26 }, 2, 1, "unlock_fever", 0, 0, UpgradeEffectType.ReadSea, 1f, true, -168f, -418f, "[행동]"),
                MakeNode("unlock_call_wave", UpgradeBranch.Explore, "조기 파도 호출", "[지금 오기] 보너스 +50%", 14, 1f, null, 1, 1, "unlock_fever", 0, 0, UpgradeEffectType.UnlockAction, 1f, true, 0f, -418f, "[행동]"),
                MakeNode("sea_glass_lens", UpgradeBranch.Explore, "바다유리 돋보기", "정산 바다유리 +12%", 12, 1.95f, null, 5, 1, "shell_eye", 0, 0, UpgradeEffectType.SeaGlassLens, 0.12f, false, 168f, -418f, "[강화]"),
                MakeNode("lucky_bottle", UpgradeBranch.Explore, "행운의 유리병", "표류병 확률과 보상 증가", 16, 1.9f, null, 5, 1, "unlock_call_wave", 0, 0, UpgradeEffectType.LuckyBottle, 1f, false, 0f, -514f, "[강화]")
            };

            // 5 coastal time-of-day tier themes (S1-10 / S11-20 / S21-30 / S31-40 / S41-50)
            var tides = new List<TideDefSO>
            {
                MakeTide(1, "아기 모래사장", "따뜻한 아침 해변", "#C9E8F6", "#FFF5DE", "#DCEAF0", 46f, -26f, 1.85f, 20, false),
                MakeTide(2, "햇살 만", "맑은 오전 해변", "#A6DCF5", "#FFF9E4", "#D6EBF4", 52f, -18f, 1.98f, 120, false),
                MakeTide(3, "조개 해변", "눈부신 한낮 해변", "#88CCF0", "#FFFFFF", "#D8ECF6", 58f, -6f, 2.08f, 350, false),
                MakeTide(4, "노을 곶", "붉은 노을빛 해안", "#D89488", "#FFB078", "#C8A4A0", 28f, 40f, 1.72f, 800, false),
                MakeTide(5, "별빛 대조수 해안", "밤바다와 등대의 수호", "#28365E", "#FFAE78", "#505A80", 18f, 58f, 1.28f, 1500, true)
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

        private static void BuildTitleScene(TMP_FontAsset font, DesignDatabaseSO db, VisualAssetCatalogSO catalog, SupabaseConfigSO supa, Material sandMat, Material oceanMat)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.70f, 0.89f, 0.96f);
            cam.orthographic = true;
            cam.orthographicSize = 5.0f;
            camGo.transform.position = new Vector3(0f, 6.8f, -7.8f);
            camGo.transform.rotation = Quaternion.Euler(34f, 0f, 0f);

            var lightGo = new GameObject("Directional Light", typeof(Light));
            var light = lightGo.GetComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.87f);
            light.intensity = 1.85f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(46f, -28f, 0f);

            var diorama = new GameObject("TitleDiorama");

            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            _ = es;

            var ctrlGo = new GameObject("TitleController", typeof(TitleSceneController));
            var ctrl = ctrlGo.GetComponent<TitleSceneController>();
            ctrl.DefaultFont = font;
            ctrl.DatabaseAsset = db;
            ctrl.VisualCatalog = catalog;
            ctrl.SupabaseConfig = supa;
            ctrl.ToonSandMaterial = sandMat;
            ctrl.OceanWaterMaterial = oceanMat;
            ctrl.DioramaRoot = diorama.transform;

            EditorSceneManager.SaveScene(scene, SceneRoot + "/TitleScene.unity");
        }

        private static void BuildGameScene(TMP_FontAsset font, DesignDatabaseSO db, VisualAssetCatalogSO catalog, SupabaseConfigSO supa, Material sandMat, Material oceanMat, Material landWaterMat)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(CameraRig));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.76f, 0.90f, 0.96f);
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
            var envRoot = new GameObject("EnvironmentRoot");
            var previewGo = new GameObject("PlacementPreview", typeof(PlacementPreview));
            var vfxGo = new GameObject("VfxManager", typeof(VfxManager));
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
                typeof(AgentVisualManager),
                typeof(CoastalEnvironmentManager));

            var gm = gmGo.GetComponent<GameManager>();
            gm.DatabaseAsset = db;
            gm.VisualCatalog = catalog;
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
            gm.EnvironmentManager = gmGo.GetComponent<CoastalEnvironmentManager>();
            gm.VfxManager = vfxGo.GetComponent<VfxManager>();
            gm.SkyController = lightGo.GetComponent<SkyAndLightingController>();
            gm.AudioManager = audioGo.GetComponent<AudioManager>();
            gm.HudController = hudGo.GetComponent<GameUiController>();
            gm.OceanTransform = oceanGo.transform;
            gm.LandWaterFilter = landWaterGo.GetComponent<MeshFilter>();
            gm.StructuresRoot = structuresRoot.transform;
            gm.AgentsRoot = agentsRoot.transform;
            gm.ShellDropsRoot = shellsRoot.transform;
            gm.PropsRoot = propsRoot.transform;
            gm.EnvironmentRoot = envRoot.transform;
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

        private static UpgradeDefSO MakeNode(string id, UpgradeBranch branch, string name, string desc, int baseCost, float growth, int[] fixedCosts, int maxLv, int minStage, string reqUpg, int reqBeach, int reqFloor, UpgradeEffectType eff, float effVal, bool isAction, float treeX, float treeY, string iconTag, string targetId = "")
        {
            return CreateOrLoadSO<UpgradeDefSO>($"{DataRoot}/Upgrades/{id}.asset", so =>
            {
                so.Data = new UpgradeData
                {
                    Id = id, Branch = branch, DisplayName = name, Description = desc,
                    BaseCost = baseCost, CostGrowth = growth, FixedCosts = fixedCosts, MaxLevel = maxLv,
                    MinTide = minStage, RequiresUpgradeId = reqUpg, RequiresBeachLevel = reqBeach,
                    RequiresTowerFloor = reqFloor, RequiresLighthouseBuilt = false,
                    EffectType = eff, EffectValue = effVal, TargetId = targetId,
                    IsActionUnlock = isAction, TreeX = treeX, TreeY = treeY, IconTag = iconTag
                };
            });
        }

        private static void ClearFolderAssets(string folderPath)
        {
            if (!AssetDatabase.IsValidFolder(folderPath)) return;
            var guids = AssetDatabase.FindAssets("", new[] { folderPath });
            for (int i = 0; i < guids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!string.IsNullOrEmpty(p)) AssetDatabase.DeleteAsset(p);
            }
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
