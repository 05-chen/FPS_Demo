using World;

namespace Match
{
    /// <summary>保持会话的下一局准备：先开新回合，成功后再回收玩家和据点。</summary>
    public static class MatchNextRoundPreparer
    {
        public static bool CanStart(MatchRoundPhase phase)
        {
            return MatchStateMachine.CanTransition(phase, MatchRoundPhase.PreparingNextRound)
                && MatchStateMachine.CanTransition(MatchRoundPhase.PreparingNextRound, MatchRoundPhase.FactionSelection);
        }

        /// <summary>
        /// 成功时玩家对象已回收、据点已重置。失败时不回收玩家，避免开局失败后场上没人。
        /// </summary>
        public static bool TryPrepare(MatchGameManager match, out string error)
        {
            error = null;
            if (match == null || !match.IsSpawned || !CanStart(match.Phase)
                || !match.ServerSetRoundPhase(MatchRoundPhase.PreparingNextRound))
            {
                error = "准备下一局阶段转换失败，未修改会话或全局回合状态。";
                return false;
            }

            if (!match.ServerBeginNewRound())
            {
                error = "准备下一局失败，未回收玩家、重置据点或通知客户端。";
                return false;
            }

            MatchPlayerDespawner.DespawnAll();
            SectorManager.ServerResetAllForNewMatch();
            match.NotifyMatchResetClientRpc();
            return true;
        }
    }
}
