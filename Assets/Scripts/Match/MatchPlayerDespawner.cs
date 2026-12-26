using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Match
{
    /// <summary>换局时回收玩家网络对象。会话连接保持不断。</summary>
    public static class MatchPlayerDespawner
    {
        public static void DespawnAll()
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network == null || !network.IsServer)
            {
                return;
            }

            List<NetworkObject> toDespawn = new List<NetworkObject>();
            foreach (ulong clientId in network.ConnectedClientsIds)
            {
                if (!network.ConnectedClients.TryGetValue(clientId, out NetworkClient client)
                    || client.PlayerObject == null)
                {
                    continue;
                }

                toDespawn.Add(client.PlayerObject);
            }

            PlayerController[] players = Object.FindObjectsByType<PlayerController>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int i = 0; i < players.Length; i++)
            {
                PlayerController player = players[i];
                if (player == null)
                {
                    continue;
                }

                NetworkObject netObj = player.NetworkObject;
                if (netObj != null && netObj.IsSpawned && !toDespawn.Contains(netObj))
                {
                    toDespawn.Add(netObj);
                }
            }

            for (int i = 0; i < toDespawn.Count; i++)
            {
                NetworkObject netObj = toDespawn[i];
                if (netObj != null && netObj.IsSpawned)
                {
                    netObj.Despawn(true);
                }
            }
        }
    }
}
