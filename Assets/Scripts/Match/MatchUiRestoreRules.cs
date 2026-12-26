namespace Match
{
    /// <summary>结算界面能否从快照恢复。不查找场景物体名称。</summary>
    public static class MatchUiRestoreRules
    {
        public static bool CanRestoreMatchEnd(
            bool matchEnded,
            bool postMatchWaiting,
            bool awaitingDismiss,
            bool awaitingPostMatchAdmission,
            uint dismissedRound,
            uint currentRound,
            bool hasLocalParticipant)
        {
            return matchEnded
                && postMatchWaiting
                && !awaitingDismiss
                && !awaitingPostMatchAdmission
                && dismissedRound != currentRound
                && hasLocalParticipant;
        }
    }
}
