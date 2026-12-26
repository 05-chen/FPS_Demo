using Config;
using Core;
using UnityEngine;

namespace Infrastructure
{
    /// <summary>出生区域登记。启用时写入运行时集合，禁用时注销。</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class SpawnZone : MonoBehaviour
    {
        [SerializeField] TeamId _team;
        [SerializeField] SpawnZoneRuntimeSet _set;

        public TeamId Team => _team;
        public BoxCollider Zone => GetComponent<BoxCollider>();

        void OnEnable()
        {
            ResolveSet()?.Register(this);
        }

        void OnDisable()
        {
            ResolveSet()?.Unregister(this);
        }

        SpawnZoneRuntimeSet ResolveSet()
        {
            if (_set != null)
            {
                return _set;
            }

            return GameConfigCatalog.SpawnZones;
        }
    }
}
