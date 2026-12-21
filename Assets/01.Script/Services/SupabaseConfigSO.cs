using UnityEngine;

namespace BeforeTheTide.Services
{
    [CreateAssetMenu(menuName = "BeforeTheTide/Config/SupabaseConfig", fileName = "SupabaseConfig")]
    public class SupabaseConfigSO : ScriptableObject
    {
        public bool UseSupabase = false;
        public string SupabaseUrl = "";
        public string AnonKey = "";
        public float TimeoutSeconds = 10f;

        public bool IsConfigured =>
            UseSupabase &&
            !string.IsNullOrWhiteSpace(SupabaseUrl) &&
            !string.IsNullOrWhiteSpace(AnonKey);
    }
}
