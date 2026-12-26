using UnityEngine;

namespace Infrastructure
{
    /// <summary>当前已启用的玩家实例。不序列化场景引用。</summary>
    [CreateAssetMenu(menuName = "FPS/Runtime Sets/Players")]
    public sealed class PlayerRuntimeSet : RuntimeSet<PlayerController>
    {
    }
}
