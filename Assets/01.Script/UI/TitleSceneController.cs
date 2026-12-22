using BeforeTheTide.Audio;
using BeforeTheTide.Data;
using BeforeTheTide.Services;
using BeforeTheTide.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BeforeTheTide.UI
{
    public class TitleSceneController : MonoBehaviour
    {
        public TMP_FontAsset DefaultFont;
        public DesignDatabaseSO DatabaseAsset;
        public VisualAssetCatalogSO VisualCatalog;
        public SupabaseConfigSO SupabaseConfig;
        public Material ToonSandMaterial;
        public Material OceanWaterMaterial;
        public Transform DioramaRoot;

        private const float IslandRadius = 4.1f;

        private Button _startButton;
        private TextMeshProUGUI _statusText;
        private AudioManager _audio;
        private Transform _sailBoat;
        private bool _busy;

        private void Start()
        {
            SessionContext.EnsureInitialized(null, DatabaseAsset);
            UiBuilderHelper.ActiveCatalog = VisualCatalog;

            _audio = FindAnyObjectByType<AudioManager>();
            if (_audio == null)
            {
                var ao = new GameObject("AudioManager");
                _audio = ao.AddComponent<AudioManager>();
            }
            _audio.SetCatalog(VisualCatalog);

            BuildDiorama();
            BuildUi();
        }

        private void BuildDiorama()
        {
            if (DioramaRoot == null) return;

            BuildIsland();

            if (VisualCatalog != null && VisualCatalog.TowerBasePrefab != null)
            {
                // Hero 3-story sculpted sandcastle with gate, walls, lighthouse, palms & parasol!
                var tRoot = new GameObject("HeroTower");
                tRoot.transform.SetParent(DioramaRoot, false);
                tRoot.transform.localPosition = new Vector3(0f, 0.04f, 0.35f);
                Spawn(VisualCatalog.TowerBasePrefab, tRoot.transform, new Vector3(0, 0f, 0), 0, 1.15f, VisualCatalog.SculptedSandGoldMat);
                Spawn(VisualCatalog.TowerMidWindowPrefab, tRoot.transform, new Vector3(0, 0.64f, 0), 0, 1.08f, VisualCatalog.SculptedSandGoldMat);
                Spawn(VisualCatalog.TowerMidPrefab, tRoot.transform, new Vector3(0, 1.16f, 0), 0, 1.02f, VisualCatalog.SculptedSandGoldMat);
                Spawn(VisualCatalog.TowerTopPrefab, tRoot.transform, new Vector3(0, 1.66f, 0), 0, 1.04f, VisualCatalog.SculptedSandGoldMat);
                Spawn(VisualCatalog.TowerRoofPrefab, tRoot.transform, new Vector3(0, 1.94f, 0), 0, 0.96f, null);
                Spawn(VisualCatalog.FlagPrefab, tRoot.transform, new Vector3(0, 2.40f, 0), 0, 0.88f, null);

                Spawn(VisualCatalog.GatePrefab, DioramaRoot, new Vector3(0f, 0.04f, -0.78f), 0f, 1.1f, VisualCatalog.SculptedSandWetMat);
                Spawn(VisualCatalog.WallStraightPrefab, DioramaRoot, new Vector3(-1.0f, 0.04f, -0.78f), 0f, 1.05f, VisualCatalog.SculptedSandWetMat);
                Spawn(VisualCatalog.WallStraightPrefab, DioramaRoot, new Vector3(1.0f, 0.04f, -0.78f), 0f, 1.05f, VisualCatalog.SculptedSandWetMat);
                Spawn(VisualCatalog.WallCornerPrefab, DioramaRoot, new Vector3(-1.9f, 0.04f, -0.78f), 270f, 1.05f, VisualCatalog.SculptedSandWetMat);
                Spawn(VisualCatalog.WallCornerPrefab, DioramaRoot, new Vector3(1.9f, 0.04f, -0.78f), 180f, 1.05f, VisualCatalog.SculptedSandWetMat);

                Spawn(VisualCatalog.LighthousePrefab, DioramaRoot, new Vector3(2.45f, 0.04f, 1.05f), -20f, 0.78f, null);
                Spawn(VisualCatalog.BeachCampPrefab, DioramaRoot, new Vector3(-2.35f, 0.04f, 0.75f), 25f, 1.1f, null);
                Spawn(VisualCatalog.PalmTallPrefab, DioramaRoot, new Vector3(-3.0f, 0.04f, 1.65f), 15f, 0.82f, null);
                Spawn(VisualCatalog.PalmBendPrefab, DioramaRoot, new Vector3(3.15f, 0.04f, 0.2f), -130f, 0.72f, null);
                Spawn(VisualCatalog.BucketPropPrefab, DioramaRoot, new Vector3(-1.35f, 0.04f, -1.65f), 22f, 1.15f, null);
                Spawn(VisualCatalog.ShovelPropPrefab, DioramaRoot, new Vector3(1.35f, 0.04f, -1.55f), -32f, 1.0f, null);
                Spawn(VisualCatalog.TreasureDecorPrefab, DioramaRoot, new Vector3(-0.75f, 0.04f, -1.55f), 18f, 0.9f, null);
                Spawn(VisualCatalog.RockSmallPrefab, DioramaRoot, new Vector3(2.8f, 0.04f, -0.95f), 40f, 0.9f, null);

                if (VisualCatalog.BoatPrefabs != null && VisualCatalog.BoatPrefabs.Length > 0)
                {
                    var b = Instantiate(VisualCatalog.BoatPrefabs[0], DioramaRoot);
                    b.transform.localPosition = new Vector3(-4.8f, -0.15f, -1.8f);
                    b.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    _sailBoat = b.transform;
                }
            }

            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "TitleOcean";
            var col = water.GetComponent<MeshCollider>();   // naming the type keeps it in stripped web builds
            if (col != null) Destroy(col);
            water.transform.SetParent(DioramaRoot, false);
            water.transform.localPosition = new Vector3(0f, -0.18f, -1.0f);
            water.transform.localScale = new Vector3(9f, 1f, 7f);
            var oceanRenderer = water.GetComponent<MeshRenderer>();
            if (OceanWaterMaterial != null) oceanRenderer.sharedMaterial = OceanWaterMaterial;
            var props = new MaterialPropertyBlock();
            props.SetVector("_Island", new Vector4(IslandRadius, IslandRadius, 0f, 0f));
            oceanRenderer.SetPropertyBlock(props);
        }

        /// <summary>Round sandbar that slopes under the water, so the ocean shader can lap at its edge.</summary>
        private void BuildIsland()
        {
            const int seg = 56;
            float[] radius = { 0f, 3.3f, 3.75f, IslandRadius, 6.4f };
            float[] height = { 0.04f, 0.04f, -0.05f, -0.17f, -1.0f };
            var dry = new Color(0.949f, 0.875f, 0.706f, 1f);
            var wet = new Color(0.776f, 0.616f, 0.416f, 1f);
            Color[] tone = { dry, dry, Color.Lerp(dry, wet, 0.35f), wet, wet };

            var verts = new Vector3[radius.Length * (seg + 1)];
            var normals = new Vector3[verts.Length];
            var colors = new Color[verts.Length];
            var tris = new int[(radius.Length - 1) * seg * 6];
            int ti = 0;
            for (int r = 0; r < radius.Length; r++)
            {
                for (int s = 0; s <= seg; s++)
                {
                    float a = s * Mathf.PI * 2f / seg;
                    int v = r * (seg + 1) + s;
                    verts[v] = new Vector3(Mathf.Sin(a) * radius[r], height[r], Mathf.Cos(a) * radius[r]);
                    normals[v] = Vector3.up;
                    colors[v] = tone[r];
                    if (r == radius.Length - 1 || s == seg) continue;
                    int n = v + seg + 1;
                    tris[ti++] = v; tris[ti++] = n; tris[ti++] = v + 1;
                    tris[ti++] = v + 1; tris[ti++] = n; tris[ti++] = n + 1;
                }
            }

            var mesh = new Mesh { name = "TitleIslandMesh", vertices = verts, normals = normals, colors = colors, triangles = tris };
            mesh.RecalculateBounds();
            var go = new GameObject("Island", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(DioramaRoot, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = ToonSandMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var props = new MaterialPropertyBlock();
            props.SetFloat("_SandDetail", 1f);
            mr.SetPropertyBlock(props);
        }

        private static void Spawn(GameObject prefab, Transform parent, Vector3 pos, float yaw, float scale, Material overrideMat)
        {
            if (prefab == null) return;
            var go = Instantiate(prefab, parent);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            if (overrideMat != null)
            {
                var rends = go.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rends.Length; i++)
                {
                    var arr = new Material[rends[i].sharedMaterials.Length];
                    for (int m = 0; m < arr.Length; m++) arr[m] = overrideMat;
                    rends[i].sharedMaterials = arr;
                }
            }
        }

        private void BuildUi()
        {
            var canvas = UiBuilderHelper.CreateMainCanvas("TitleCanvas");
            var root = canvas.transform;

            var title = UiBuilderHelper.CreateText("GameTitle", root, "밀물 전에", DefaultFont, 92f, UiTheme.Paper);
            UiTheme.ApplyOutline(title);
            UiBuilderHelper.SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -84f), new Vector2(720f, 112f));
            UiMotion.On(title).Show(0.1f);

            var sub = UiBuilderHelper.CreateText("Subtitle", root, "사촌동생의 모래성을 파도에서 지켜요", DefaultFont, UiTheme.Heading, UiTheme.Paper);
            UiTheme.ApplyOutline(sub);
            UiBuilderHelper.SetRect(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -156f), new Vector2(720f, 36f));
            UiMotion.On(sub).Show(0.25f);

            _startButton = UiBuilderHelper.CreateButton("StartButton", root, "시작하기", DefaultFont, UiTheme.Title, UiTheme.Primary, UiTheme.Ink, () =>
            {
                _ = HandleStart();
            }, false);
            UiBuilderHelper.SetRect(_startButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 88f), new Vector2(288f, 84f));

            _statusText = UiBuilderHelper.CreateText("Status", root, "", DefaultFont, UiTheme.Body, Color.white);
            UiTheme.ApplyOutline(_statusText);
            UiBuilderHelper.SetRect(_statusText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(440f, 28f));

        }

        private async Awaitable HandleStart()
        {
            if (_busy) return;
            _busy = true;
            if (_startButton != null) _startButton.interactable = false;
            _audio?.UnlockAndStartAmbience();
            _audio?.PlayConfirm();
            if (_statusText != null) _statusText.text = "해변으로 이동 중...";
            await SessionContext.Auth.SignInGuestAsync();
            await EnterGameScene();
        }

        private async Awaitable EnterGameScene()
        {
            SessionContext.Database = await SessionContext.DesignProvider.LoadAsync();
            SessionContext.InitialSaveData = await SessionContext.Repository.LoadAsync(SessionContext.Auth.UserId, SessionContext.Auth.AccessToken);
            SceneManager.LoadScene("GameScene");
        }

        private void Update()
        {
            if (DioramaRoot != null)
                DioramaRoot.rotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.22f) * 14f, 0f);
            if (_sailBoat != null)
            {
                // Drifts beside the island; a full crossing would sail over the sand
                _sailBoat.localPosition = new Vector3(-5.0f + Mathf.Sin(Time.time * 0.3f) * 0.45f, -0.15f + Mathf.Sin(Time.time * 2.2f) * 0.05f, -2.1f);
            }
        }
    }
}
