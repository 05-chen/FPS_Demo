using System.Collections.Generic;
using UnityEngine;

namespace World
{
    /// <summary>维护圈内唯一 ClientId 和触发器记录；统计时复用集合，不复制整份名单。</summary>
    internal sealed class StrongpointOccupantTracker
    {
        struct TrackedCollider
        {
            public Collider Collider;
            public int InstanceId;
            public ulong ClientId;
        }

        readonly HashSet<ulong> _occupants = new HashSet<ulong>();
        readonly List<TrackedCollider> _colliders = new List<TrackedCollider>();
        readonly List<ulong> _pendingRemoval = new List<ulong>();
        readonly HashSet<ulong> _liveIds = new HashSet<ulong>();

        internal int Count => _occupants.Count;
        internal void Add(ulong clientId) => _occupants.Add(clientId);

        internal void Enter(Collider other)
        {
            if (!SectorTriggerFilter.TryGetPlayerClientId(other, out ulong clientId) ||
                !StrongpointPlayerCounter.CanCountOccupant(clientId))
            {
                return;
            }

            Add(clientId);
            foreach (TrackedCollider tracked in _colliders)
            {
                if (tracked.ClientId == clientId && tracked.Collider == other)
                {
                    return;
                }
            }

            _colliders.Add(new TrackedCollider
            {
                Collider = other,
                InstanceId = other.GetInstanceID(),
                ClientId = clientId
            });
        }

        /// <summary>退出时玩家组件可能已失效，仍可按缓存的碰撞体识别。</summary>
        internal bool TryExit(Collider other)
        {
            if (SectorTriggerFilter.TryGetPlayerClientId(other, out ulong clientId))
            {
                Remove(clientId);
                return true;
            }

            if (other == null)
            {
                return false;
            }

            int instanceId = other.GetInstanceID();
            for (int i = 0; i < _colliders.Count; i++)
            {
                TrackedCollider tracked = _colliders[i];
                if (tracked.InstanceId == instanceId || tracked.Collider == other)
                {
                    Remove(tracked.ClientId);
                    return true;
                }
            }

            return false;
        }

        internal void Remove(ulong clientId)
        {
            _occupants.Remove(clientId);
            for (int i = _colliders.Count - 1; i >= 0; i--)
            {
                if (_colliders[i].ClientId == clientId)
                {
                    _colliders.RemoveAt(i);
                }
            }
        }

        /// <summary>死亡可能只禁用 CharacterController，不触发退出。Mock 不依赖碰撞体。</summary>
        internal void CleanInvalidEntries(List<StrongpointArea.MockOccupant> mocks)
        {
            _liveIds.Clear();
            for (int i = _colliders.Count - 1; i >= 0; i--)
            {
                TrackedCollider tracked = _colliders[i];
                Collider collider = tracked.Collider;
                if (!collider || !collider.enabled || collider.gameObject == null || !collider.gameObject.activeInHierarchy)
                {
                    _colliders.RemoveAt(i);
                    continue;
                }

                _liveIds.Add(tracked.ClientId);
            }

            foreach (var mock in mocks)
            {
                _liveIds.Add(mock.ClientId);
            }

            _occupants.IntersectWith(_liveIds);
        }

        /// <summary>服务端以本次实际在圈的玩家为准，保留不在连接表里的 Dummy。</summary>
        internal void Reconcile(HashSet<ulong> active, HashSet<ulong> withPlayerObject)
        {
            _pendingRemoval.Clear();
            foreach (ulong id in _occupants)
            {
                if (!active.Contains(id) && (withPlayerObject.Contains(id) || !SectorTestDummy.IsTracked(id)))
                {
                    _pendingRemoval.Add(id);
                }
            }

            foreach (ulong id in _pendingRemoval)
            {
                Remove(id);
            }
        }
    }
}
