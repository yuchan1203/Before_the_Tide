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
        public SupabaseConfigSO SupabaseConfig;
        public Material ToonSandMaterial;
        public Material OceanWaterMaterial;
        public Transform DioramaRoot;

        private GameObject _startStage;
        private GameObject _loginPanel;
        private TMP_InputField _emailInput;
        private TMP_InputField _passwordInput;
        private TextMeshProUGUI _statusText;
        private Button _loginBtn;
        private Button _signUpBtn;
        private Button _guestBtn;
        private AudioManager _audio;
        private bool _busy;

        private void Start()
        {
            SessionContext.EnsureInitialized(SupabaseConfig, DatabaseAsset);

            _audio = FindAnyObjectByType<AudioManager>();
            if (_audio == null)
            {
                var ao = new GameObject("AudioManager");
                _audio = ao.AddComponent<AudioManager>();
            }

            BuildDiorama();
            BuildUi();
        }

        private void BuildDiorama()
        {
            if (DioramaRoot == null) return;
            // Friendly low-poly title sandcastle vignette
            var sand = ProceduralMeshFactory.CreatePart("Island", PrimitiveType.Cylinder, DioramaRoot, new Vector3(0f, -0.3f, 0f), new Vector3(6.8f, 0.35f, 5.2f), ProceduralMeshFactory.DrySand, ToonSandMaterial);
            sand.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var tower = ProceduralMeshFactory.BuildStructureVisual("tower", 3, true, true, false, ToonSandMaterial);
            tower.transform.SetParent(DioramaRoot, false);
            tower.transform.localPosition = new Vector3(0f, 0.05f, 0.3f);

            var wallL = ProceduralMeshFactory.BuildStructureVisual("wall", 1, false, false, false, ToonSandMaterial);
            wallL.transform.SetParent(DioramaRoot, false);
            wallL.transform.localPosition = new Vector3(-1.15f, 0.05f, -0.25f);

            var wallR = ProceduralMeshFactory.BuildStructureVisual("wall", 1, false, false, false, ToonSandMaterial);
            wallR.transform.SetParent(DioramaRoot, false);
            wallR.transform.localPosition = new Vector3(1.15f, 0.05f, -0.25f);

            var props = ProceduralMeshFactory.BuildBeachProps(ToonSandMaterial);
            props.transform.SetParent(DioramaRoot, false);
            props.transform.localPosition = new Vector3(-1.5f, 0.05f, -1.1f);

            var lh = ProceduralMeshFactory.BuildStructureVisual("lighthouse", 1, false, false, false, ToonSandMaterial);
            lh.transform.SetParent(DioramaRoot, false);
            lh.transform.localPosition = new Vector3(2.0f, 0.05f, 1.0f);
            lh.transform.localScale = Vector3.one * 0.72f;

            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "TitleOcean";
            var col = water.GetComponent<Collider>();
            if (col != null) Destroy(col);
            water.transform.SetParent(DioramaRoot, false);
            water.transform.localPosition = new Vector3(0f, -0.18f, -1.5f);
            water.transform.localScale = new Vector3(8f, 1f, 6f);
            if (OceanWaterMaterial != null) water.GetComponent<MeshRenderer>().sharedMaterial = OceanWaterMaterial;
        }

        private void BuildUi()
        {
            var canvas = UiBuilderHelper.CreateMainCanvas("TitleCanvas");
            var root = canvas.transform;

            // Title Banner
            var titleBox = UiBuilderHelper.CreatePanel("TitleBox", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-360f, -195f), new Vector2(360f, -45f), new Color(0.98f, 0.95f, 0.88f, 0.88f), true);
            var title = UiBuilderHelper.CreateText("GameTitle", titleBox, "밀물 전에", DefaultFont, 62f, UiBuilderHelper.NavyInk);
            UiBuilderHelper.SetRect(title.rectTransform, new Vector2(0, 0.35f), new Vector2(1, 1), Vector2.zero, Vector2.zero);

            var sub = UiBuilderHelper.CreateText("Subtitle", titleBox, "Before the Tide - 파도가 오기 전에 모래성을 쌓아요", DefaultFont, 21f, UiBuilderHelper.MutedInk);
            UiBuilderHelper.SetRect(sub.rectTransform, new Vector2(0, 0.04f), new Vector2(1, 0.38f), Vector2.zero, Vector2.zero);

            // Stage 1: Click to start (unlocks WebGL audio)
            _startStage = new GameObject("StartStage", typeof(RectTransform));
            _startStage.transform.SetParent(root, false);
            var sRt = _startStage.GetComponent<RectTransform>();
            sRt.anchorMin = Vector2.zero;
            sRt.anchorMax = Vector2.one;
            sRt.offsetMin = Vector2.zero;
            sRt.offsetMax = Vector2.zero;

            var startBtn = UiBuilderHelper.CreateButton("StartButton", _startStage.transform, "클릭해서 시작", DefaultFont, 30f, UiBuilderHelper.BucketRed, Color.white, () =>
            {
                _audio?.UnlockAndStartAmbience();
                _audio?.PlayUiClick();
                _startStage.SetActive(false);
                _loginPanel.SetActive(true);
            });
            UiBuilderHelper.SetRect(startBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(320f, 76f));

            // Stage 2: Login / Guest Panel
            _loginPanel = UiBuilderHelper.CreatePanel("LoginPanel", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-240f, -195f), new Vector2(240f, 115f), UiBuilderHelper.CreamBg, true).gameObject;
            var lp = _loginPanel.transform;

            var lTitle = UiBuilderHelper.CreateText("LoginTitle", lp, "바닷가 입장하기", DefaultFont, 26f, UiBuilderHelper.NavyInk);
            UiBuilderHelper.SetRect(lTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(400f, 40f));

            bool hasServer = SupabaseConfig != null && SupabaseConfig.IsConfigured;
            var modeLabel = UiBuilderHelper.CreateText("ModeLabel", lp, hasServer ? "서버 연동 활성 (Supabase)" : "로컬 저장 모드 (게스트 바로 가능)", DefaultFont, 17f, UiBuilderHelper.MutedInk);
            UiBuilderHelper.SetRect(modeLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(420f, 26f));

            _emailInput = UiBuilderHelper.CreateInputField("EmailInput", lp, "email@example.com", DefaultFont, false);
            UiBuilderHelper.SetRect(_emailInput.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -108f), new Vector2(380f, 42f));

            _passwordInput = UiBuilderHelper.CreateInputField("PasswordInput", lp, "비밀번호 (영문/숫자)", DefaultFont, true);
            UiBuilderHelper.SetRect(_passwordInput.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -158f), new Vector2(380f, 42f));

            _loginBtn = UiBuilderHelper.CreateButton("LoginBtn", lp, "로그인", DefaultFont, 21f, UiBuilderHelper.DeepOcean, Color.white, () => _ = HandleAuth(false));
            UiBuilderHelper.SetRect(_loginBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-98f, -214f), new Vector2(182f, 46f));

            _signUpBtn = UiBuilderHelper.CreateButton("SignUpBtn", lp, "회원가입", DefaultFont, 21f, UiBuilderHelper.WaterTeal, UiBuilderHelper.NavyInk, () => _ = HandleAuth(true));
            UiBuilderHelper.SetRect(_signUpBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(98f, -214f), new Vector2(182f, 46f));

            _guestBtn = UiBuilderHelper.CreateButton("GuestBtn", lp, "게스트로 바로 시작", DefaultFont, 22f, UiBuilderHelper.BucketRed, Color.white, () => _ = HandleGuest());
            UiBuilderHelper.SetRect(_guestBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 42f), new Vector2(380f, 48f));

            _statusText = UiBuilderHelper.CreateText("Status", lp, "", DefaultFont, 16f, UiBuilderHelper.BucketRed);
            UiBuilderHelper.SetRect(_statusText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(440f, 24f));

            _loginPanel.SetActive(false);

            var ver = UiBuilderHelper.CreateText("Footer", root, "Unity 6 | WebGL2 / PC | 12판 3시간 인크리멘탈 초안", DefaultFont, 16f, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.BottomRight);
            UiBuilderHelper.SetRect(ver.rectTransform, new Vector2(0.5f, 0f), new Vector2(1f, 0.08f), new Vector2(-18f, 12f), new Vector2(-20f, 0f));
        }

        private async Awaitable HandleAuth(bool isSignUp)
        {
            if (_busy) return;
            _busy = true;
            _statusText.color = UiBuilderHelper.MutedInk;
            _statusText.text = "처리 중...";
            _audio?.PlayUiClick();

            var res = isSignUp
                ? await SessionContext.Auth.SignUpAsync(_emailInput.text, _passwordInput.text)
                : await SessionContext.Auth.SignInAsync(_emailInput.text, _passwordInput.text);

            if (!res.Success)
            {
                _statusText.color = UiBuilderHelper.BucketRed;
                _statusText.text = res.ErrorMessage;
                _busy = false;
                return;
            }

            await EnterGameScene();
        }

        private async Awaitable HandleGuest()
        {
            if (_busy) return;
            _busy = true;
            _statusText.color = UiBuilderHelper.MutedInk;
            _statusText.text = "해변으로 이동 중...";
            _audio?.PlayUiClick();

            await SessionContext.Auth.SignInGuestAsync();
            await EnterGameScene();
        }

        private async Awaitable EnterGameScene()
        {
            SessionContext.Database = await SessionContext.DesignProvider.LoadAsync();
            SessionContext.InitialSaveData = await SessionContext.Repository.LoadAsync(SessionContext.Auth.UserId, SessionContext.Auth.AccessToken);
            SessionContext.StatusNotice = SessionContext.DesignProvider.SourceNote;
            SceneManager.LoadScene("GameScene");
        }

        private void Update()
        {
            if (DioramaRoot != null)
            {
                DioramaRoot.rotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.25f) * 14f, 0f);
            }
        }
    }
}
