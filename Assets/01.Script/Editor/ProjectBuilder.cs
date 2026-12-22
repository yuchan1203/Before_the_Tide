using System.Collections.Generic;
using BeforeTheTide.Services;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BeforeTheTide.Editor
{
    public static class ProjectBuilder
    {
        private const string DataRoot = DesignDatabaseBuilder.DataRoot;
        private const string MatRoot = "Assets/04.Image/Materials";
        private const string SceneRoot = SceneBuilder.SceneRoot;
        private const string JuaFontPath = "Assets/ThirdParty/TextMesh Pro/Fonts/주아.asset";
        private const string SurvivorFontPath = "Assets/ThirdParty/TextMesh Pro/Fonts/생존자.asset";
        private const string TmpSettingsPath = "Assets/ThirdParty/TextMesh Pro/Resources/TMP Settings.asset";

        [MenuItem("BeforeTheTide/Rebuild All Assets & Scenes")]
        public static string BuildAll()
        {
            DesignDatabaseBuilder.EnsureFolder(DataRoot);
            DesignDatabaseBuilder.EnsureFolder(MatRoot);

            var jua = ConfigureKoreanFonts();
            var catalog = AssetPrefabBaker.BakeAll();
            var dbAsset = DesignDatabaseBuilder.Build();
            var supaAsset = DesignDatabaseBuilder.CreateOrLoadSO<SupabaseConfigSO>(DataRoot + "/SupabaseConfig.asset", so =>
            {
                so.UseSupabase = false;
                so.SupabaseUrl = "";
                so.AnonKey = "";
                so.TimeoutSeconds = 10f;
            });

            SceneBuilder.BuildTitleScene(jua, dbAsset, catalog, supaAsset, catalog.TerrainSandMat, catalog.OceanWaterMat);
            SceneBuilder.BuildSkillTreeScene(jua, dbAsset, catalog, supaAsset);
            SceneBuilder.BuildGameScene(jua, dbAsset, catalog, supaAsset, catalog.TerrainSandMat, catalog.OceanWaterMat, catalog.LandWaterMat);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(SceneRoot + "/TitleScene.unity", true),
                new EditorBuildSettingsScene(SceneRoot + "/SkillTreeScene.unity", true),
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
    }
}
