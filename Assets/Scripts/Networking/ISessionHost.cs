using System.Collections;
using UnityEngine;

namespace Networking
{
    /// <summary>
    /// 会话服务共用的宿主：状态通知与协程。由 <see cref="SteamLobbySession"/> 实现。
    /// </summary>
    public interface ISessionHost
    {
        LobbySessionState State { get; }

        void Notify(string message);

        void Fail(string message);

        /// <summary>结束当前会话并恢复大厅入口。</summary>
        void LeaveSession();

        void SetState(LobbySessionState state);

        Coroutine Run(IEnumerator routine);

        void Halt(Coroutine routine);
    }
}
