using BeforeTheTide.Audio;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Prestige;
using BeforeTheTide.Services;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BeforeTheTide.UI
{
    public class SkillTreeSceneController : MonoBehaviour
    {
        public TMP_FontAsset DefaultFont;
        public DesignDatabaseSO DatabaseAsset;
        public VisualAssetCatalogSO VisualCatalog;
        public SupabaseConfigSO SupabaseConfig;

        private readonly GameSaveCoordinator _saveCoordinator = new GameSaveCoordinator();
        private GameDesignDatabase _db;
        private GameState _state;
        private UpgradeShopSystem _shop;
        private AudioManager _audio;
        private SkillTreeController _tree;
        private bool _transitioning;

        private async void Start()
        {
            Time.timeScale = 1f;
            SessionContext.EnsureInitialized(SupabaseConfig, DatabaseAsset);
            UiBuilderHelper.ActiveCatalog = VisualCatalog;

            if (SessionContext.Database == null)
                SessionContext.Database = await SessionContext.DesignProvider.LoadAsync();
            _db = SessionContext.Database;

            _state = new GameState();
            await _saveCoordinator.LoadInitialAsync(_state);
            _state.EnsureStarterUpgrades(_db.Balance.StarterUpgradeIds);

            _audio = FindAnyObjectByType<AudioManager>();
            if (_audio == null)
            {
                var ao = new GameObject("AudioManager");
                _audio = ao.AddComponent<AudioManager>();
            }
            _audio.SetCatalog(VisualCatalog);
            _audio.SetVolumes(_state.MusicVolume, _state.SfxVolume);

            _shop = new UpgradeShopSystem(_db, _state);

            var canvas = UiBuilderHelper.CreateMainCanvas("SkillTreeCanvas");
            _tree = gameObject.AddComponent<SkillTreeController>();
            _tree.BuildStandalone(
                canvas.transform,
                _db,
                _state,
                _shop,
                VisualCatalog,
                DefaultFont,
                _audio,
                stage => _ = DeployToGameScene(stage),
                () => _ = ReturnToTitle(),
                () => _ = SaveProgress());
        }

        private async Awaitable SaveProgress()
        {
            SessionContext.InitialSaveData = _state.ToSaveData();
            await _saveCoordinator.SaveAsync(_state);
        }

        private async Awaitable DeployToGameScene(int stage)
        {
            if (_transitioning) return;
            _transitioning = true;
            _audio?.PlayConfirm();
            _state.CurrentStage = Mathf.Clamp(stage, 1, _state.HighestUnlockedStage);
            SessionContext.InitialSaveData = _state.ToSaveData();
            await _saveCoordinator.SaveAsync(_state);
            SceneManager.LoadScene("GameScene");
        }

        private async Awaitable ReturnToTitle()
        {
            if (_transitioning) return;
            _transitioning = true;
            _audio?.PlayUiClick();
            SessionContext.InitialSaveData = _state.ToSaveData();
            await _saveCoordinator.SaveAsync(_state);
            SceneManager.LoadScene("TitleScene");
        }
    }
}
