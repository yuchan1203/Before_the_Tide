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
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace BeforeTheTide.Editor
{
    public static class SceneBuilder
    {
        public const string SceneRoot = "Assets/00.Scene";

        public static void BuildTitleScene(TMP_FontAsset font, DesignDatabaseSO db, VisualAssetCatalogSO catalog, SupabaseConfigSO supa, Material sandMat, Material oceanMat)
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
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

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

        public static void BuildSkillTreeScene(TMP_FontAsset font, DesignDatabaseSO db, VisualAssetCatalogSO catalog, SupabaseConfigSO supa)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.24f, 0.34f, 0.48f);
            cam.orthographic = true;

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var ctrlGo = new GameObject("SkillTreeSceneController", typeof(SkillTreeSceneController));
            var ctrl = ctrlGo.GetComponent<SkillTreeSceneController>();
            ctrl.DefaultFont = font;
            ctrl.DatabaseAsset = db;
            ctrl.VisualCatalog = catalog;
            ctrl.SupabaseConfig = supa;

            EditorSceneManager.SaveScene(scene, SceneRoot + "/SkillTreeScene.unity");
        }

        public static string BuildSkillTreeSceneOnly()
        {
            var font = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/ThirdParty/TextMesh Pro/Fonts/주아.asset");
            var db = UnityEditor.AssetDatabase.LoadAssetAtPath<DesignDatabaseSO>("Assets/03.Data/DesignDatabase.asset");
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualAssetCatalogSO>("Assets/03.Data/VisualAssetCatalog.asset");
            var supa = UnityEditor.AssetDatabase.LoadAssetAtPath<SupabaseConfigSO>("Assets/03.Data/SupabaseConfig.asset");
            BuildSkillTreeScene(font, db, catalog, supa);
            UnityEditor.EditorBuildSettings.scenes = new[]
            {
                new UnityEditor.EditorBuildSettingsScene(SceneRoot + "/TitleScene.unity", true),
                new UnityEditor.EditorBuildSettingsScene(SceneRoot + "/SkillTreeScene.unity", true),
                new UnityEditor.EditorBuildSettingsScene(SceneRoot + "/GameScene.unity", true)
            };
            UnityEditor.AssetDatabase.SaveAssets();
            return "OK";
        }

        public static void BuildGameScene(TMP_FontAsset font, DesignDatabaseSO db, VisualAssetCatalogSO catalog, SupabaseConfigSO supa, Material sandMat, Material oceanMat, Material landWaterMat)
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

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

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
    }
}
