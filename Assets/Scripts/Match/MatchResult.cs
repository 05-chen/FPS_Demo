using Core;

namespace Match
{
    /// <summary>一局结算快照。胜者、是否推平、回合号一次带齐。</summary>
    public readonly struct MatchResult
    {
        public readonly TeamId Winner;
        public readonly bool Sweep;
        public readonly uint RoundId;

        public MatchResult(TeamId winner, bool sweep, uint roundId)
        {
            Winner = winner;
            Sweep = sweep;
            RoundId = roundId;
        }

        public bool HasPlayableWinner => TeamIdUtil.IsPlayable(Winner);
    }
}
