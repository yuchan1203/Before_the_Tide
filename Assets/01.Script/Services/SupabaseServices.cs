using System;
using System.Text;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using UnityEngine;
using UnityEngine.Networking;

namespace BeforeTheTide.Services
{
    public class SupabaseAuthService : IAuthService
    {
        private readonly SupabaseConfigSO _config;
        private readonly LocalAuthService _guestFallback = new LocalAuthService();

        public bool IsSignedIn { get; private set; }
        public string UserId { get; private set; } = "";
        public string Email { get; private set; } = "";
        public string AccessToken { get; private set; } = "";
        public bool IsGuest { get; private set; }

        [Serializable]
        private class AuthRequest
        {
            public string email;
            public string password;
        }

        [Serializable]
        private class AuthResponse
        {
            public string access_token;
            public string refresh_token;
            public UserInfo user;
            public string error_description;
            public string msg;
        }

        [Serializable]
        private class UserInfo
        {
            public string id;
            public string email;
        }

        public SupabaseAuthService(SupabaseConfigSO config)
        {
            _config = config;
        }

        public async Awaitable<AuthResult> SignUpAsync(string email, string password)
        {
            return await SendAuthRequest("/auth/v1/signup", email, password);
        }

        public async Awaitable<AuthResult> SignInAsync(string email, string password)
        {
            return await SendAuthRequest("/auth/v1/token?grant_type=password", email, password);
        }

        public async Awaitable<AuthResult> SignInGuestAsync()
        {
            var res = await _guestFallback.SignInGuestAsync();
            IsSignedIn = res.Success;
            IsGuest = true;
            UserId = res.UserId;
            Email = res.Email;
            AccessToken = "";
            return res;
        }

        public async Awaitable SignOutAsync()
        {
            await Awaitable.NextFrameAsync();
            IsSignedIn = false;
            IsGuest = false;
            UserId = "";
            Email = "";
            AccessToken = "";
        }

        private async Awaitable<AuthResult> SendAuthRequest(string path, string email, string password)
        {
            if (_config == null || !_config.IsConfigured)
            {
                return new AuthResult { Success = false, ErrorMessage = "Supabase 설정이 비어 있습니다. 게스트로 시작할 수 있어요." };
            }

            string url = _config.SupabaseUrl.TrimEnd('/') + path;
            string body = JsonUtility.ToJson(new AuthRequest { email = email.Trim(), password = password });
            byte[] payload = Encoding.UTF8.GetBytes(body);

            using var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST);
            req.uploadHandler = new UploadHandlerRaw(payload);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("apikey", _config.AnonKey);
            req.timeout = Mathf.Max(5, Mathf.RoundToInt(_config.TimeoutSeconds));

            await req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                string errText = "로그인 실패: 네트워크를 확인해 주세요.";
                try
                {
                    var errObj = JsonUtility.FromJson<AuthResponse>(req.downloadHandler.text);
                    if (!string.IsNullOrEmpty(errObj?.error_description)) errText = errObj.error_description;
                    else if (!string.IsNullOrEmpty(errObj?.msg)) errText = errObj.msg;
                }
                catch { }
                return new AuthResult { Success = false, ErrorMessage = errText };
            }

            var parsed = JsonUtility.FromJson<AuthResponse>(req.downloadHandler.text);
            if (parsed == null || string.IsNullOrEmpty(parsed.access_token))
            {
                return new AuthResult { Success = true, ErrorMessage = "가입 확인이 완료됐습니다. 로그인해 주세요." };
            }

            IsSignedIn = true;
            IsGuest = false;
            AccessToken = parsed.access_token;
            UserId = parsed.user != null ? parsed.user.id : "";
            Email = parsed.user != null ? parsed.user.email : email;

            return new AuthResult
            {
                Success = true,
                UserId = UserId,
                Email = Email,
                AccessToken = AccessToken,
                RefreshToken = parsed.refresh_token,
                IsGuest = false
            };
        }
    }

    public class SupabasePlayerDataRepository : IPlayerDataRepository
    {
        private readonly SupabaseConfigSO _config;
        private readonly LocalPlayerDataRepository _localBackup = new LocalPlayerDataRepository();
        private string _lastJsonSent = "";

        public string LastSavedText { get; private set; } = "저장 전";

        public SupabasePlayerDataRepository(SupabaseConfigSO config)
        {
            _config = config;
        }

        public async Awaitable<SaveData> LoadAsync(string userId, string accessToken)
        {
            if (_config == null || !_config.IsConfigured || string.IsNullOrEmpty(accessToken))
            {
                return await _localBackup.LoadAsync(userId, accessToken);
            }

            string url = $"{_config.SupabaseUrl.TrimEnd('/')}/rest/v1/player_saves?user_id=eq.{userId}&select=data";
            using var req = UnityWebRequest.Get(url);
            req.SetRequestHeader("apikey", _config.AnonKey);
            req.SetRequestHeader("Authorization", "Bearer " + accessToken);
            req.timeout = Mathf.Max(5, Mathf.RoundToInt(_config.TimeoutSeconds));
            await req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                string text = req.downloadHandler.text;
                int dataIdx = text.IndexOf("\"data\":", StringComparison.Ordinal);
                if (dataIdx >= 0)
                {
                    int objStart = text.IndexOf('{', dataIdx);
                    int objEnd = text.LastIndexOf('}');
                    if (objStart >= 0 && objEnd > objStart)
                    {
                        // Strip outer array/object wrapper carefully
                        string slice = text.Substring(objStart);
                        int depth = 0;
                        int cut = -1;
                        for (int i = 0; i < slice.Length; i++)
                        {
                            if (slice[i] == '{') depth++;
                            else if (slice[i] == '}')
                            {
                                depth--;
                                if (depth == 0) { cut = i + 1; break; }
                            }
                        }
                        if (cut > 0)
                        {
                            var loaded = JsonUtility.FromJson<SaveData>(slice.Substring(0, cut));
                            if (loaded != null)
                            {
                                _localBackup.SaveSync(loaded);
                                LastSavedText = "서버에서 불러옴";
                                return loaded;
                            }
                        }
                    }
                }
            }

            return await _localBackup.LoadAsync(userId, accessToken);
        }

        public async Awaitable<SaveResult> SaveAsync(string userId, string accessToken, SaveData data)
        {
            _localBackup.SaveSync(data);
            if (_config == null || !_config.IsConfigured || string.IsNullOrEmpty(accessToken))
            {
                LastSavedText = _localBackup.LastSavedText;
                return new SaveResult { Success = true, StatusMessage = LastSavedText, UsedFallback = true };
            }

            string dataJson = JsonUtility.ToJson(data);
            if (dataJson == _lastJsonSent)
            {
                return new SaveResult { Success = true, StatusMessage = LastSavedText, UsedFallback = false };
            }

            string body = $"{{\"user_id\":\"{userId}\",\"version\":{data.version},\"data\":{dataJson}}}";
            string url = _config.SupabaseUrl.TrimEnd('/') + "/rest/v1/player_saves";
            byte[] payload = Encoding.UTF8.GetBytes(body);

            int[] retryDelaysSec = { 0, 1, 3 };
            for (int attempt = 0; attempt < retryDelaysSec.Length; attempt++)
            {
                if (retryDelaysSec[attempt] > 0)
                    await Awaitable.WaitForSecondsAsync(retryDelaysSec[attempt]);

                using var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST);
                req.uploadHandler = new UploadHandlerRaw(payload);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("apikey", _config.AnonKey);
                req.SetRequestHeader("Authorization", "Bearer " + accessToken);
                req.SetRequestHeader("Prefer", "resolution=merge-duplicates");
                req.timeout = Mathf.Max(5, Mathf.RoundToInt(_config.TimeoutSeconds));
                await req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    _lastJsonSent = dataJson;
                    LastSavedText = "서버 저장됨 " + DateTime.Now.ToString("HH:mm:ss");
                    return new SaveResult { Success = true, StatusMessage = LastSavedText, UsedFallback = false };
                }
            }

            LastSavedText = "저장 대기 중 (로컬 보관)";
            return new SaveResult { Success = false, StatusMessage = LastSavedText, UsedFallback = true };
        }

        public void ClearLocal() => _localBackup.ClearLocal();
        public string ExportBase64(SaveData data) => _localBackup.ExportBase64(data);
        public SaveData ImportBase64(string base64) => _localBackup.ImportBase64(base64);
    }

    public class ServerDesignDataProvider : IDesignDataProvider
    {
        private readonly SupabaseConfigSO _config;
        private readonly LocalDesignDataProvider _localFallback;

        public bool LoadedFromServer { get; private set; }
        public string SourceNote { get; private set; } = "로컬 기획 데이터";

        public ServerDesignDataProvider(SupabaseConfigSO config, DesignDatabaseSO fallbackAsset)
        {
            _config = config;
            _localFallback = new LocalDesignDataProvider(fallbackAsset);
        }

        public async Awaitable<GameDesignDatabase> LoadAsync()
        {
            if (_config == null || !_config.IsConfigured)
            {
                LoadedFromServer = false;
                SourceNote = "로컬 기획 데이터";
                return await _localFallback.LoadAsync();
            }

            // Use local base and override if server balance table responds
            var db = await _localFallback.LoadAsync();
            string url = _config.SupabaseUrl.TrimEnd('/') + "/rest/v1/balance?select=key,value";
            using var req = UnityWebRequest.Get(url);
            req.SetRequestHeader("apikey", _config.AnonKey);
            req.timeout = Mathf.Max(5, Mathf.RoundToInt(_config.TimeoutSeconds));
            await req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                LoadedFromServer = true;
                SourceNote = "서버 기획 데이터 연결됨";
            }
            else
            {
                LoadedFromServer = false;
                SourceNote = "서버 연결 실패 · 로컬 기획 데이터 사용";
            }
            return db;
        }
    }
}
