using BeforeTheTide.Core;
using BeforeTheTide.Data;

namespace BeforeTheTide.Services
{
    public static class SessionContext
    {
        public static IAuthService Auth { get; set; }
        public static IPlayerDataRepository Repository { get; set; }
        public static IDesignDataProvider DesignProvider { get; set; }
        public static GameDesignDatabase Database { get; set; }
        public static SaveData InitialSaveData { get; set; }
        public static string StatusNotice { get; set; } = "";

        public static void EnsureInitialized(SupabaseConfigSO supabaseConfig, DesignDatabaseSO localDatabase)
        {
            if (Auth == null)
            {
                Auth = (supabaseConfig != null && supabaseConfig.IsConfigured)
                    ? (IAuthService)new SupabaseAuthService(supabaseConfig)
                    : new LocalAuthService();
            }
            if (Repository == null)
            {
                Repository = (supabaseConfig != null && supabaseConfig.IsConfigured)
                    ? (IPlayerDataRepository)new SupabasePlayerDataRepository(supabaseConfig)
                    : new LocalPlayerDataRepository();
            }
            if (DesignProvider == null)
            {
                DesignProvider = (supabaseConfig != null && supabaseConfig.IsConfigured)
                    ? (IDesignDataProvider)new ServerDesignDataProvider(supabaseConfig, localDatabase)
                    : new LocalDesignDataProvider(localDatabase);
            }
            if (Database == null && localDatabase != null)
            {
                Database = localDatabase.ToRuntimeData();
            }
        }
    }
}
