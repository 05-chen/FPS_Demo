using System.Collections.Generic;
using Core;
using Unity.Netcode;
using UnityEngine;

namespace World
{
    /// <summary>只统计符合资格的存活人数，权重由 SectorManager 处理。</summary>
    internal sealed class StrongpointPlayerCounter
    {
        readonly HashSet<ulong> _active = new HashSet<ulong>();
        readonly HashSet<ulong> _withPlayerObject = new HashSet<ulong>();

        internal static bool CanCountOccupant(ulong clientId) =>
            SectorTestDummy.IsTracked(clientId) || SteamLobbySession.CanCountClientForCapture(clientId);

        /// <summary>优先统计真人；仅当没有合格真人且调试开关开启时使用 Mock。</summary>
        internal void Evaluate(Collider zone, StrongpointOccupantTracker tracker,
            List<StrongpointArea.MockOccupant> mocks, out int redCount, out int blueCount)
        {
            redCount = 0;
            blueCount = 0;
            NetworkManager network = NetworkManager.Singleton;
            if (network != null && network.IsServer)
            {
                _active.Clear();
                _withPlayerObject.Clear();
                var ids = network.ConnectedClientsIds;
                var clients = network.ConnectedClients;
                // 直接检查服务端玩家位置，补上 Trigger 漏报；倒地、离圈或失去资格立即移除。
                for (int i = 0; i < ids.Count; i++)
                {
                    ulong id = ids[i];
                    if (!clients.TryGetValue(id, out var client) || client.PlayerObject == null)
                    {
                        continue;
                    }

                    _withPlayerObject.Add(id);
                    if (!CanCountOccupant(id) || !IsLivingInside(client.PlayerObject, zone) || !_active.Add(id))
                    {
                        continue;
                    }

                    tracker.Add(id);
                    CountTeam(PlayerRegistry.GetPlayerTeam(id), ref redCount, ref blueCount);
                }

                tracker.Reconcile(_active, _withPlayerObject);
                if (_active.Count > 0)
                {
                    return;
                }
            }

            if (!DebugCommandGate.IsEnabled)
            {
                return;
            }

            foreach (var mock in mocks)
            {
                if (mock.Life == PlayerLifeState.Alive)
                {
                    CountTeam(mock.Team, ref redCount, ref blueCount);
                }
            }
        }

        static void CountTeam(TeamId team, ref int redCount, ref int blueCount)
        {
            if (team == TeamId.Red)
            {
                redCount++;
            }
            else if (team == TeamId.Blue)
            {
                blueCount++;
            }
        }

        /// <summary>Trigger 的 ClosestPoint 不可靠，球形区域按球心距离判断，避免把包围盒角落算进圈内。</summary>
        static bool IsLivingInside(NetworkObject player, Collider zone)
        {
            if (zone == null || player.GetComponent<PlayerHealth>() is not PlayerHealth health ||
                health.LifeState != PlayerLifeState.Alive)
            {
                return false;
            }

            Vector3 position = player.transform.position;
            if (zone is SphereCollider sphere)
            {
                StrongpointArea.ResolveSphere(sphere, out Vector3 center, out float radius);
                return (position - center).sqrMagnitude <= radius * radius;
            }

            return zone.bounds.Contains(position);
        }
    }
}
