using Networking.Session;

namespace Match
{
    /// <summary>退出或新会话时清加入表和场景加载订阅。不关闭 Steam / NGO。</summary>
    public static class MatchSessionCleanup
    {
        public static void ResetAdmissionAndLoad(PlayerAdmissionService admission, MatchSceneLoader sceneLoader)
        {
            admission?.Clear();
            sceneLoader?.Cancel();
        }
    }
}
