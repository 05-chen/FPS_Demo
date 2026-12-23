using World;

/// <summary>仅允许同一回合内已死亡的参赛者复活；单机练习没有比赛对象。</summary>
public static class RespawnRules
{
    /// <summary>联机检查死亡时记录的回合，不能用当前回合覆盖旧请求。</summary>
    public static bool CanRespawn(MatchRoundPhase phase, uint deathRound, uint currentRound,
        bool dead, bool participant, bool offlinePractice)
    {
        if (!dead || !participant || deathRound != currentRound) return false;
        return phase == MatchRoundPhase.Playing && currentRound != 0
            || offlinePractice && phase == MatchRoundPhase.None && currentRound == 0;
    }
}
