using World;

namespace Match
{
    /// <summary>生成玩家前的资格判断。不创建对象，也不改网络状态。</summary>
    public static class SpawnEligibilityRules
    {
        public static bool CanSpawn(
            bool isServer,
            bool spawnManagerSpawned,
            MatchRoundPhase phase,
            bool matchOver,
            bool listening,
            bool clientConnected,
            bool participantAllowed,
            bool playableTeam)
        {
            return isServer
                && spawnManagerSpawned
                && MatchRules.AllowsPlayerSpawn(phase)
                && !matchOver
                && listening
                && clientConnected
                && participantAllowed
                && playableTeam;
        }

        /// <summary>连接上已有生成过的玩家对象时复用，避免同一客户端出现第二具身体。</summary>
        public static bool ShouldReuseExistingPlayer(bool playerObjectSpawned) => playerObjectSpawned;
    }
}
