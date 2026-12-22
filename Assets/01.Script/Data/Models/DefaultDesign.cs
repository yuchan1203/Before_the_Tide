using System.Collections.Generic;

namespace BeforeTheTide.Data
{
    /// <summary>
    /// The design tables. DesignDatabaseBuilder writes them into 03.Data, and tests and the balance
    /// simulation read them directly, so both always see the same numbers.
    /// </summary>
    public static class DefaultDesign
    {
        public const string RootUpgradeId = "castle_seed";

        public static List<WorkerData> Workers() => new List<WorkerData>
        {
            W("gather_0", "삽 든 친구", WorkerJob.Gather, 0, 1, 10, "#F6C744"),
            W("gather_1", "이모와 삼촌", WorkerJob.Gather, 1, 10, 1000, "#E68AC3"),
            W("gather_2", "굴착기", WorkerJob.Gather, 2, 100, 40000, "#F29A38"),
            W("gather_3", "채굴 드릴", WorkerJob.Gather, 3, 1000, 1200000, "#D9643A"),
            W("gather_4", "모래 로봇", WorkerJob.Gather, 4, 10000, 24000000, "#8E7CC3"),

            W("build_0", "흙손 든 친구", WorkerJob.Build, 0, 0.5, 15, "#7BC96F"),
            W("build_1", "동네 목수", WorkerJob.Build, 1, 4, 1500, "#3E9B6B"),
            W("build_2", "크레인", WorkerJob.Build, 2, 32, 60000, "#3E7BB6"),
            W("build_3", "불도저 부대", WorkerJob.Build, 3, 256, 1800000, "#2F5F9E"),
            W("build_4", "건설 로봇", WorkerJob.Build, 4, 2048, 36000000, "#5A6FD0"),

            W("water_0", "양동이 친구", WorkerJob.Water, 0, 0.15, 20, "#5BBCC4"),
            W("water_1", "호스 든 아빠", WorkerJob.Water, 1, 1.2, 2000, "#3BA4D8"),
            W("water_2", "펌프차", WorkerJob.Water, 2, 9.6, 80000, "#E8483B"),
            W("water_3", "물탱크 헬기", WorkerJob.Water, 3, 77, 2400000, "#C9352A"),
            W("water_4", "바다 로봇", WorkerJob.Water, 4, 614, 48000000, "#1F7A9C")
        };

        public static List<UpgradeData> Upgrades() => new List<UpgradeData>
        {
            U(RootUpgradeId, "모래성의 씨앗", "사촌동생의 모래성을 지키는 여정의 시작", 0, 1, 1, "", UpgradeEffect.None, 0, "core_seed", 0, 0),

            // Left: digging
            U("strong_hands", "튼튼한 손", "직접 퍼는 모래 x2", 25, 9, 12, RootUpgradeId, UpgradeEffect.ClickPower, 2, "hands", -190, 0),
            U("hold_dig", "연속 퍼기", "누르고 있으면 계속 퍼요", 60, 1, 1, "strong_hands", UpgradeEffect.HoldDig, 1, "hold_dig", -365, 82),
            U("click_share", "손발이 척척", "한 번 퍼낼 때 초당 모래의 3%를 더 얻어요", 400, 21, 5, "strong_hands", UpgradeEffect.ClickShare, 0.03, "friends", -365, -82),
            U("gather_tools", "좋은 삽", "모으는 일꾼 모두 x1.5", 150, 10.5, 12, "hold_dig", UpgradeEffect.GatherMult, 1.5, "dig", -545, 82),
            U("hire_discount", "동네 소문", "일꾼 부르는 값 -5%", 3000, 37.5, 5, "click_share", UpgradeEffect.HireDiscount, 0.05, "rumor", -545, -82),

            // Up: building
            U("build_tools", "튼튼한 틀", "쌓는 일꾼 모두 x1.5", 180, 10.5, 12, RootUpgradeId, UpgradeEffect.BuildMult, 1.5, "wall", 0, 140),
            U("keep_wall", "기초 다지기", "뚫려도 벽이 10% 더 남아요", 600, 18, 4, "build_tools", UpgradeEffect.KeepWall, 0.10, "foundation", -165, 236),
            U("erosion_cut", "젖은 모래 비법", "파도에 깎이는 양 -10%", 900, 21, 5, "build_tools", UpgradeEffect.ErosionCut, 0.10, "wet_sand", 165, 236),
            U("all_mult", "온 가족 출동", "모든 일꾼 x1.3", 5000, 16.5, 8, "build_tools", UpgradeEffect.AllMult, 1.3, "helpers", 0, 316),

            // Right: water and bracing
            U("water_tools", "큰 양동이", "물 긷는 일꾼 모두 x1.5", 200, 10.5, 12, RootUpgradeId, UpgradeEffect.WaterMult, 1.5, "water", 190, 0),
            U("brace_tap", "힘껏 밀기", "연타로 버티는 힘 +25%", 250, 13.5, 5, "water_tools", UpgradeEffect.BraceTap, 0.25, "shield", 365, 82),
            U("brace_max", "다 함께 버티기", "버티는 힘 한계 +10%", 1200, 21, 5, "brace_tap", UpgradeEffect.BraceMax, 0.10, "sandbag", 545, 82),
            U("long_ebb", "긴 썰물", "파도 사이 시간 +1.5초", 800, 18, 4, "water_tools", UpgradeEffect.LongEbb, 1.5, "ebb_clock", 365, -82),

            // Down: rewards
            U("wave_reward", "조개 줍기", "파도를 막은 보상 x1.5", 120, 12, 8, RootUpgradeId, UpgradeEffect.WaveReward, 1.5, "shell", 0, -140),
            U("call_wave", "파도 부르기", "[지금 오기]로 서두르면 보상 +50%", 300, 1, 1, "wave_reward", UpgradeEffect.CallWave, 1, "call_wave", -165, -236),
            U("fever", "신나는 시간", "열심히 퍼면 8초 동안 모든 일이 x2", 500, 1, 1, "wave_reward", UpgradeEffect.Fever, 1, "bolt", 165, -236),
            U("fever_length", "지치지 않아", "신나는 시간 +1초", 4000, 22.5, 4, "fever", UpgradeEffect.FeverLength, 1, "early_start", 165, -372)
        };

        public static List<TideData> Tides() => new List<TideData>
        {
            T(0, "아기 모래사장", "#C9E8F6", "#FFF5DE", "#DCEAF0", 46f, -26f, 1.85f),
            T(1, "햇살 만", "#A6DCF5", "#FFF9E4", "#D6EBF4", 52f, -18f, 1.98f),
            T(2, "조개 해변", "#88CCF0", "#FFFFFF", "#D8ECF6", 58f, -6f, 2.08f),
            T(3, "노을 곶", "#D89488", "#FFB078", "#C8A4A0", 28f, 40f, 1.72f),
            T(4, "별빛 해안", "#28365E", "#FFAE78", "#505A80", 18f, 58f, 1.28f)
        };

        private static WorkerData W(string id, string name, WorkerJob job, int tier, double output, double cost, string hex)
            => new WorkerData { Id = id, DisplayName = name, Job = job, Tier = tier, Output = output, BaseCost = cost, UnlockStage = tier * 2 + 1, ShirtHex = hex };

        private static UpgradeData U(string id, string name, string desc, double cost, double growth, int max, string parent, UpgradeEffect effect, double value, string icon, float x, float y)
            => new UpgradeData { Id = id, DisplayName = name, Description = desc, BaseCost = cost, CostGrowth = growth, MaxLevel = max, RequiresUpgradeId = parent, Effect = effect, EffectValue = value, IconId = icon, TreeX = x, TreeY = y };

        private static TideData T(int tier, string title, string sky, string sun, string amb, float pitch, float yaw, float intensity)
            => new TideData { Tier = tier, Title = title, SkyColorHex = sky, SunColorHex = sun, AmbientColorHex = amb, SunPitch = pitch, SunYaw = yaw, SunIntensity = intensity };
    }
}
