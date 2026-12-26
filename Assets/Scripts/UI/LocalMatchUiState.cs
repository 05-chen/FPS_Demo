namespace UI
{
    /// <summary>本机界面状态。业务层读这里，不直接点名 UI 单例。</summary>
    public static class LocalMatchUiState
    {
        public static bool AwaitingPostMatchAdmission { get; set; }

        public static bool MatchEndAwaitingDismiss => MatchEndUI.IsAwaitingDismiss;

        public static bool DisconnectAwaitingDismiss => DisconnectNoticeUI.IsAwaitingDismiss;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            AwaitingPostMatchAdmission = false;
        }
    }
}
