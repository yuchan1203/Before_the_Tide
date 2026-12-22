using BeforeTheTide.Services;
using UnityEngine;

namespace BeforeTheTide.Core
{
    /// <summary>
    /// Handles initial save loading, manual/auto-saving, save status text,
    /// and local save resets.
    /// </summary>
    public class GameSaveCoordinator
    {
        private const float AutoSaveIntervalSec = 15f;
        private float _autoSaveTimer;

        public string StatusText { get; private set; } = "";

        public async Awaitable LoadInitialAsync(GameState state)
        {
            SaveData loaded = SessionContext.InitialSaveData;
            if (loaded == null && SessionContext.Repository != null && SessionContext.Auth != null)
            {
                loaded = await SessionContext.Repository.LoadAsync(
                    SessionContext.Auth.UserId,
                    SessionContext.Auth.AccessToken);
            }
            state.LoadFromSaveData(loaded);
        }

        public async Awaitable SaveAsync(SaveData data)
        {
            if (SessionContext.Repository == null || SessionContext.Auth == null || data == null)
                return;

            var res = await SessionContext.Repository.SaveAsync(
                SessionContext.Auth.UserId,
                SessionContext.Auth.AccessToken,
                data);
            StatusText = res.StatusMessage;
        }

        /// <summary>True when it is time for the owner to save.</summary>
        public bool TickAutoSave(float unscaledDeltaTime)
        {
            _autoSaveTimer += unscaledDeltaTime;
            if (_autoSaveTimer < AutoSaveIntervalSec) return false;
            _autoSaveTimer = 0f;
            return true;
        }

        public void ResetSave(GameState state)
        {
            _autoSaveTimer = 0f;
            SessionContext.InitialSaveData = null;
            SessionContext.Repository?.ClearLocal();
            state?.ResetAll();
        }
    }
}
