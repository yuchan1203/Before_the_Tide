using System;
using System.Text;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using UnityEngine;

namespace BeforeTheTide.Services
{
    public class LocalAuthService : IAuthService
    {
        private const string PrefEmailKey = "btt_local_email";

        public bool IsSignedIn { get; private set; }
        public string UserId { get; private set; } = "local_player";
        public string Email { get; private set; } = "guest@local";
        public string AccessToken { get; private set; } = "";
        public bool IsGuest { get; private set; } = true;

        public async Awaitable<AuthResult> SignUpAsync(string email, string password)
        {
            await Awaitable.NextFrameAsync();
            if (string.IsNullOrWhiteSpace(email) || !email.Contains("@"))
            {
                return new AuthResult { Success = false, ErrorMessage = "이메일 형식을 확인해 주세요." };
            }
            if (string.IsNullOrWhiteSpace(password) || password.Length < 4)
            {
                return new AuthResult { Success = false, ErrorMessage = "비밀번호는 4자 이상 입력해 주세요." };
            }

            IsSignedIn = true;
            IsGuest = false;
            Email = email.Trim();
            UserId = "local_" + Mathf.Abs(Email.GetHashCode());
            PlayerPrefs.SetString(PrefEmailKey, Email);
            PlayerPrefs.Save();

            return new AuthResult
            {
                Success = true,
                UserId = UserId,
                Email = Email,
                IsGuest = false
            };
        }

        public async Awaitable<AuthResult> SignInAsync(string email, string password)
        {
            return await SignUpAsync(email, password);
        }

        public async Awaitable<AuthResult> SignInGuestAsync()
        {
            await Awaitable.NextFrameAsync();
            IsSignedIn = true;
            IsGuest = true;
            Email = "게스트(로컬 저장)";
            UserId = "local_guest";
            return new AuthResult
            {
                Success = true,
                UserId = UserId,
                Email = Email,
                IsGuest = true
            };
        }

        public async Awaitable SignOutAsync()
        {
            await Awaitable.NextFrameAsync();
            IsSignedIn = false;
            AccessToken = "";
            Email = "";
            UserId = "";
        }
    }

    public class LocalPlayerDataRepository : IPlayerDataRepository
    {
        public const string SaveKey = "save_v1";
        public string LastSavedText { get; private set; } = "저장 전";

        public async Awaitable<SaveData> LoadAsync(string userId, string accessToken)
        {
            await Awaitable.NextFrameAsync();
            return LoadSync();
        }

        public SaveData LoadSync()
        {
            string json = PlayerPrefs.GetString(SaveKey, "");
            if (string.IsNullOrEmpty(json))
            {
                return new SaveData();
            }

            try
            {
                var data = JsonUtility.FromJson<SaveData>(json);
                if (data == null) return new SaveData();
                if (data.version != 1)
                {
                    data.version = 1;
                    data.run = null;
                }
                return data;
            }
            catch
            {
                return new SaveData();
            }
        }

        public async Awaitable<SaveResult> SaveAsync(string userId, string accessToken, SaveData data)
        {
            await Awaitable.NextFrameAsync();
            SaveSync(data);
            return new SaveResult
            {
                Success = true,
                StatusMessage = LastSavedText,
                UsedFallback = true
            };
        }

        public void SaveSync(SaveData data)
        {
            if (data == null) return;
            string json = JsonUtility.ToJson(data);
            PlayerPrefs.SetString(SaveKey, json);
            PlayerPrefs.Save();
            LastSavedText = "로컬 저장됨 " + DateTime.Now.ToString("HH:mm:ss");
        }

        public void ClearLocal()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
            LastSavedText = "초기화됨";
        }

        public string ExportBase64(SaveData data)
        {
            if (data == null) return "";
            string json = JsonUtility.ToJson(data);
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        }

        public SaveData ImportBase64(string base64)
        {
            if (string.IsNullOrWhiteSpace(base64)) return null;
            try
            {
                byte[] bytes = Convert.FromBase64String(base64.Trim());
                string json = Encoding.UTF8.GetString(bytes);
                var data = JsonUtility.FromJson<SaveData>(json);
                if (data != null && data.version != 1)
                {
                    data.version = 1;
                    data.run = null;
                }
                return data;
            }
            catch
            {
                return null;
            }
        }
    }

    public class LocalDesignDataProvider : IDesignDataProvider
    {
        private readonly DesignDatabaseSO _databaseAsset;

        public bool LoadedFromServer => false;
        public string SourceNote => "로컬 기획 데이터";

        public LocalDesignDataProvider(DesignDatabaseSO databaseAsset)
        {
            _databaseAsset = databaseAsset;
        }

        public async Awaitable<GameDesignDatabase> LoadAsync()
        {
            await Awaitable.NextFrameAsync();
            if (_databaseAsset != null)
            {
                return _databaseAsset.ToRuntimeData();
            }
            return new GameDesignDatabase(null, null, null, null, null, null, null);
        }
    }
}
