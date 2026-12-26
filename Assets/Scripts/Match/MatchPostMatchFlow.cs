using Config;
using World;

namespace Match
{
    /// <summary>赛后等待。只切到结算等待阶段，不关 Steam / NGO 会话。</summary>
    public static class MatchPostMatchFlow
    {
        public static float WaitSeconds =>
            GameConfigCatalog.Match != null ? GameConfigCatalog.Match.PostMatchWaitSeconds : 5f;

        public static bool TryEnterWaiting(MatchGameManager match)
        {
            return match != null
                && match.IsSpawned
                && match.ServerSetRoundPhase(MatchRoundPhase.PostMatchWaiting);
        }
    }
}
