using BeforeTheTide.Core;
using BeforeTheTide.Data;
using UnityEngine;

namespace BeforeTheTide.Services
{
    public struct AuthResult
    {
        public bool Success;
        public string UserId;
        public string Email;
        public string AccessToken;
        public string RefreshToken;
        public string ErrorMessage;
        public bool IsGuest;
    }

    public struct SaveResult
    {
        public bool Success;
        public string StatusMessage;
        public bool UsedFallback;
    }

    public interface IAuthService
    {
        bool IsSignedIn { get; }
        string UserId { get; }
        string Email { get; }
        string AccessToken { get; }
        bool IsGuest { get; }

        Awaitable<AuthResult> SignUpAsync(string email, string password);
        Awaitable<AuthResult> SignInAsync(string email, string password);
        Awaitable<AuthResult> SignInGuestAsync();
        Awaitable SignOutAsync();
    }

    public interface IPlayerDataRepository
    {
        string LastSavedText { get; }
        Awaitable<SaveData> LoadAsync(string userId, string accessToken);
        Awaitable<SaveResult> SaveAsync(string userId, string accessToken, SaveData data);
        void ClearLocal();
        string ExportBase64(SaveData data);
        SaveData ImportBase64(string base64);
    }

    public interface IDesignDataProvider
    {
        bool LoadedFromServer { get; }
        string SourceNote { get; }
        Awaitable<GameDesignDatabase> LoadAsync();
    }
}
