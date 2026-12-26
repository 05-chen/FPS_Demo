namespace Core
{
    /// <summary>选阵营提示只发一次。未登记、已选阵营或已经提示过的连接不再弹窗。</summary>
    public static class FactionPromptRules
    {
        public static bool ShouldPrompt(
            PlayerSessionStatus status,
            bool hasChosenTeam,
            bool alreadyPrompted)
        {
            return status != PlayerSessionStatus.None
                && !hasChosenTeam
                && !alreadyPrompted;
        }
    }
}
