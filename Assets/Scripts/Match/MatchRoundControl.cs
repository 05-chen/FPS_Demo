using World;

namespace Match
{
    /// <summary>回合控制门闩。真正写入阶段仍由 MatchGameManager 经状态机提交。</summary>
    public static class MatchRoundControl
    {
        public static bool CanBeginNewRound(MatchRoundPhase phase)
        {
            return phase == MatchRoundPhase.None || phase == MatchRoundPhase.PreparingNextRound;
        }

        public static bool CanEnterPlaying(MatchRoundPhase phase)
        {
            return phase == MatchRoundPhase.FactionSelection || phase == MatchRoundPhase.None;
        }
    }
}
