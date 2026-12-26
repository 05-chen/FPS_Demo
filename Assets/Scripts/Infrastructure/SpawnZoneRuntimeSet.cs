using UnityEngine;

namespace Infrastructure
{
    /// <summary>当前场景里已启用的出生区域。</summary>
    [CreateAssetMenu(menuName = "FPS/Runtime Sets/Spawn Zones")]
    public sealed class SpawnZoneRuntimeSet : RuntimeSet<SpawnZone>
    {
    }
}
