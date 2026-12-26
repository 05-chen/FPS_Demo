using System.Collections.Generic;
using Core;
using UnityEngine;

namespace World
{
    /// <summary>
    /// 核心争夺圈。半径以挂在同一物体上的 SphereCollider 为准（当前场景为 8 米），不是大战区盒子。
    /// 只统计 Alive 玩家，每人计 1 人头，不在此处乘 captureWeight。
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class StrongpointArea : MonoBehaviour
    {
        [Header("据点数据")]
        public SectorData sectorData;

        [Header("占领权重")]
        [Tooltip("由 SectorManager 应用；核心圈只统计实际人数。")]
        [SerializeField] int captureWeight = 1;

        readonly StrongpointOccupantTracker _tracker = new StrongpointOccupantTracker();
        readonly StrongpointPlayerCounter _counter = new StrongpointPlayerCounter();
        readonly List<MockOccupant> _mockOccupants = new List<MockOccupant>();

        public int CaptureWeight => captureWeight;

        /// <summary>
        /// 触发器没有刚体时，CharacterController 的 OnTriggerEnter 会丢。
        /// 黑盒测试会自己加刚体；场景上的核心圈以前没有，人站在球里也不进名单。
        /// </summary>
        void Awake()
        {
            Rigidbody body = GetComponent<Rigidbody>();
            if (body == null)
            {
                body = gameObject.AddComponent<Rigidbody>();
            }

            body.isKinematic = true;
            body.useGravity = false;
            EnsureRuntimeRing();
        }

        /// <summary>场景视图里画出核心球，避免把 100×30 的大战区当成占点范围。</summary>
        void OnDrawGizmos()
        {
            ResolveSphere(out Vector3 center, out float radius);
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.95f);
            Gizmos.DrawWireSphere(center, radius);
        }

        /// <summary>运行时在球的赤道画一圈，进游戏也能看见 8 米边界。</summary>
        void EnsureRuntimeRing()
        {
            LineRenderer ring = GetComponent<LineRenderer>();
            if (ring == null)
            {
                ring = gameObject.AddComponent<LineRenderer>();
            }

            const int segments = 48;
            ring.useWorldSpace = true;
            ring.loop = true;
            ring.positionCount = segments;
            ring.widthMultiplier = 0.12f;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.receiveShadows = false;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                ring.material = new Material(shader);
            }

            Color color = new Color(1f, 0.85f, 0.2f, 0.9f);
            ring.startColor = color;
            ring.endColor = color;

            ResolveSphere(out Vector3 center, out float radius);
            for (int i = 0; i < segments; i++)
            {
                float angle = i / (float)segments * Mathf.PI * 2f;
                ring.SetPosition(i, center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
            }
        }

        /// <summary>优先用 SphereCollider 的世界半径；没有球时退回 8 米。</summary>
        void ResolveSphere(out Vector3 center, out float radius)
        {
            if (GetComponent<Collider>() is SphereCollider sphere)
            {
                ResolveSphere(sphere, out center, out radius);
                return;
            }

            center = transform.position;
            radius = 8f;
        }

        internal static void ResolveSphere(SphereCollider sphere, out Vector3 center, out float radius)
        {
            center = sphere.transform.TransformPoint(sphere.center);
            Vector3 scale = sphere.transform.lossyScale;
            float maxScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            radius = sphere.radius * maxScale;
        }

        /// <summary>灰盒 Mock：虚拟圈内玩家（无需真实 Player 实例）。</summary>
        public struct MockOccupant
        {
            public ulong ClientId;
            public TeamId Team;
            public PlayerLifeState Life;
        }

        void OnTriggerEnter(Collider other) => _tracker.Enter(other);

        void OnTriggerExit(Collider other)
        {
            if (!_tracker.TryExit(other))
            {
                CleanInvalidEntries();
            }
        }

        /// <summary>玩家掉线时由 SectorManager 回调清理。</summary>
        public void OnClientDisconnected(ulong clientId)
        {
            RemoveOccupant(clientId);
            RemoveMockRecord(clientId);
        }

        void RemoveMockRecord(ulong clientId)
        {
            for (int i = _mockOccupants.Count - 1; i >= 0; i--)
            {
                if (_mockOccupants[i].ClientId == clientId)
                {
                    _mockOccupants.RemoveAt(i);
                }
            }
        }

        /// <summary>按 ClientId 清掉圈内记录与 Collider 缓存，避免幽灵人数。</summary>
        public void RemoveOccupant(ulong clientId) => _tracker.Remove(clientId);

        /// <summary>丢掉已 Destroy / 未激活的 Collider。不依赖 OnTriggerExit 或 Dummy OnDestroy。</summary>
        public void CleanInvalidEntries() => _tracker.CleanInvalidEntries(_mockOccupants);

        /// <summary>兼容旧调用名，内部转到 CleanInvalidEntries。</summary>
        public void CleanupUnusedReferences() => CleanInvalidEntries();

        /// <summary>当前核心圈 Client 数量（含 Mock / Dummy）。读前先清已销毁引用。</summary>
        public int DebugOccupantCount
        {
            get
            {
                CleanInvalidEntries();
                return _tracker.Count;
            }
        }

        /// <summary>灰盒：指定阵营当前 Alive Mock 人数。</summary>
        public int DebugCountMocks(TeamId team)
        {
            int count = 0;
            for (int i = 0; i < _mockOccupants.Count; i++)
            {
                MockOccupant occupant = _mockOccupants[i];
                if (occupant.Team == team && occupant.Life == PlayerLifeState.Alive)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>灰盒：按增量增减某阵营模拟人数，最少为 0。</summary>
        public void DebugAdjustMockCount(TeamId team, int delta, PlayerLifeState life = PlayerLifeState.Alive)
        {
            if (!TeamIdUtil.IsPlayable(team) || delta == 0)
            {
                return;
            }

            int next = Mathf.Clamp(DebugCountMocks(team) + delta, 0, 16);
            ReplaceTeamMocks(team, next, life);
        }

        void ReplaceTeamMocks(TeamId team, int count, PlayerLifeState life)
        {
            ulong baseId = team == TeamId.Red ? 9100UL : 9200UL;
            for (int i = _mockOccupants.Count - 1; i >= 0; i--)
            {
                if (_mockOccupants[i].Team != team)
                {
                    continue;
                }

                RemoveOccupant(_mockOccupants[i].ClientId);
                _mockOccupants.RemoveAt(i);
            }

            for (int i = 0; i < count; i++)
            {
                DebugInjectMockPlayer(baseId + (ulong)i, team, life);
            }
        }

        /// <summary>灰盒：把全部 Mock 标为死亡，用于验证 Dead 不计分。</summary>
        public void DebugMarkMocksDead()
        {
            for (int i = 0; i < _mockOccupants.Count; i++)
            {
                MockOccupant occupant = _mockOccupants[i];
                occupant.Life = PlayerLifeState.Dead;
                _mockOccupants[i] = occupant;
            }
        }

        /// <summary>灰盒：注入虚拟玩家并写入圈内集合。</summary>
        public void DebugInjectMockPlayer(ulong clientId, TeamId team, PlayerLifeState life = PlayerLifeState.Alive)
        {
            _tracker.Add(clientId);
            RemoveMockRecord(clientId);
            _mockOccupants.Add(new MockOccupant
            {
                ClientId = clientId,
                Team = team,
                Life = life
            });
        }

        /// <summary>灰盒：模拟死亡 / 传送离开，清掉指定 Mock。</summary>
        public void DebugRemoveMockPlayer(ulong clientId)
        {
            OnClientDisconnected(clientId);
        }

        /// <summary>灰盒：清空全部 Mock 与圈内记录。</summary>
        public void DebugClearMocks()
        {
            for (int i = 0; i < _mockOccupants.Count; i++)
            {
                RemoveOccupant(_mockOccupants[i].ClientId);
            }

            _mockOccupants.Clear();
        }

        /// <summary>输出圈内 Alive 红/蓝人数，不乘权重。仅无真人且调试模式（Alt+F9）开启时计入 Mock。</summary>
        public void EvaluateActivePlayers(out int redCount, out int blueCount)
        {
            CleanInvalidEntries();
            _counter.Evaluate(GetComponent<Collider>(), _tracker, _mockOccupants, out redCount, out blueCount);
        }
    }
}
