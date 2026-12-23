using World;

namespace Match
{
    /// <summary>
    /// 比赛规则门闩：阶段是否允许生成 / 选阵营 / 开局加载。
    /// 资格表仍由 <see cref="Core.PlayerSessionRoster"/> 负责。
    /// </summary>
    public static class MatchRules
    {
        /// <summary>仅为本局尚未关闭结果的参赛者恢复结算。</summary>
        public static bool CanShowResult(MatchRoundPhase phase, uint round, uint participantRound, uint dismissedRound) =>
            MatchRoundPhaseRules.IsPostMatchWaitingPhase(phase) && round != 0
            && participantRound == round && dismissedRound != round;

        public static bool AllowsPlayerSpawn(MatchRoundPhase phase) =>
            !MatchRoundPhaseRules.IsPostMatchBlocked(phase);

        public static bool AllowsFactionSubmit(MatchRoundPhase phase) =>
            !MatchRoundPhaseRules.IsPostMatchBlocked(phase);

        public static bool AllowsIndependentFactionSpawn(MatchRoundPhase phase) =>
            MatchRoundPhaseRules.AllowsIndependentFactionSpawn(phase);

        public static bool IsMatchInProgress(MatchRoundPhase phase) =>
            phase == MatchRoundPhase.Playing;

        public static bool IsAwaitingNextRound(MatchRoundPhase phase) =>
            MatchRoundPhaseRules.IsPostMatchWaitingPhase(phase)
            || phase == MatchRoundPhase.PreparingNextRound;
    }
}
