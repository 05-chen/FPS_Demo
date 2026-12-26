using Core;
using UnityEngine;

namespace Infrastructure
{
    /// <summary>出生点查询。需要返回坐标，所以用接口而不是事件。</summary>
    public interface ISpawnService
    {
        bool TryGetSpawnPose(TeamId team, out Vector3 position, out Quaternion rotation);
    }
}
