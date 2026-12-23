using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine.SceneManagement;

namespace Match
{
    public enum MatchSceneLoadResult { Pending, Completed, Failed, TimedOut, Cancelled }

    /// <summary>只等待 NGO 自己的超时判定。完成回调内复制名单，下一帧再处理断线。</summary>
    public sealed class MatchSceneLoader
    {
        NetworkSceneManager _scenes;
        string _sceneName;
        readonly HashSet<ulong> _timedOut = new HashSet<ulong>();
        public IEnumerable<ulong> TimedOutClients => _timedOut;
        public MatchSceneLoadResult Result { get; private set; } = MatchSceneLoadResult.Cancelled;

        /// <summary>同一时间只持有一次加载订阅。</summary>
        public void Begin(NetworkManager network, string sceneName)
        {
            if (_scenes != null) return;
            _timedOut.Clear();
            _sceneName = sceneName;
            _scenes = network.SceneManager;
            if (_scenes == null)
            {
                Result = MatchSceneLoadResult.Failed;
                return;
            }
            Result = MatchSceneLoadResult.Pending;
            _scenes.OnLoadEventCompleted += OnLoaded;
            var status = _scenes.LoadScene(sceneName, LoadSceneMode.Single);
            if (status != SceneEventProgressStatus.Started)
            {
                GameLog.Error("Match", "场景加载请求失败：" + sceneName + " status=" + status);
                Finish(MatchSceneLoadResult.Failed);
            }
        }

        /// <summary>远端超时不应使主机和已完成的客户端退出。</summary>
        void OnLoaded(string name, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
        {
            if (name != _sceneName || mode != LoadSceneMode.Single || _scenes == null) return;
            if (timedOut != null) _timedOut.UnionWith(timedOut);
            Finish(ResolveResult(completed, _timedOut));
        }

        /// <summary>根据 NGO 的主机完成记录决定能否启动本局。</summary>
        public static MatchSceneLoadResult ResolveResult(ICollection<ulong> completed, ICollection<ulong> timedOut)
        {
            if (timedOut.Contains(NetworkManager.ServerClientId)) return MatchSceneLoadResult.TimedOut;
            return completed != null && completed.Contains(NetworkManager.ServerClientId)
                ? MatchSceneLoadResult.Completed : MatchSceneLoadResult.Failed;
        }

        /// <summary>停止等待时立即解绑，不能依赖 Unity 停止协程时执行 finally。</summary>
        public void Cancel() => Finish(MatchSceneLoadResult.Cancelled);

        void Finish(MatchSceneLoadResult result)
        {
            if (_scenes != null) _scenes.OnLoadEventCompleted -= OnLoaded;
            _scenes = null;
            Result = result;
        }
    }
}
