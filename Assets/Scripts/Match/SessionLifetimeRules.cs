namespace Match
{
    public enum SessionObjectKind
    {
        SteamSession = 0,
        NgoNetwork = 1,
        MatchScene = 2,
        RoundState = 3,
        PlayerObject = 4
    }

    /// <summary>
    /// 会话、场景、回合和玩家对象的存活时间。
    /// Steam 会话由 SteamLobbySession 跨场景保留；NGO NetworkManager 自身会 DontDestroyOnLoad。
    /// 场景、回合状态和玩家对象随场景或换局清理。界面跨场景保留留给后续 UI 阶段处理。
    /// </summary>
    public static class SessionLifetimeRules
    {
        public static bool SurvivesSceneChange(SessionObjectKind kind)
        {
            return kind == SessionObjectKind.SteamSession || kind == SessionObjectKind.NgoNetwork;
        }

        public static bool SurvivesRoundChange(SessionObjectKind kind)
        {
            return kind == SessionObjectKind.SteamSession
                || kind == SessionObjectKind.NgoNetwork
                || kind == SessionObjectKind.MatchScene;
        }
    }
}
