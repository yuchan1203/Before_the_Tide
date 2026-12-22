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
        private const float AutoSaveIntervalSec = 60f;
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

        public async Awaitable SaveAsync(GameState state)
        {
            if (SessionContext.Repository == null || SessionContext.Auth == null || state == null)
                return;

            var res = await SessionContext.Repository.SaveAsync(
                SessionContext.Auth.UserId,
                SessionContext.Auth.AccessToken,
                state.ToSaveData());
            StatusText = res.StatusMessage;
        }

        public void TickAutoSave(float unscaledDeltaTime, GameState state)
        {
            _autoSaveTimer += unscaledDeltaTime;
            if (_autoSaveTimer >= AutoSaveIntervalSec)
            {
                _autoSaveTimer = 0f;
                _ = SaveAsync(state);
            }
        }

        public void ResetSave(GameState state)
        {
            _autoSaveTimer = 0f;
            SessionContext.Repository?.ClearLocal();
            state?.ResetAll();
        }
    }
}
