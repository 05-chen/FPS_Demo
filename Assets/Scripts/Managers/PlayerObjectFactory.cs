using Unity.Netcode;
using UnityEngine;

namespace Managers
{
    /// <summary>实例化并生成玩家网络对象。调用前须确认该客户端还没有玩家对象。</summary>
    public static class PlayerObjectFactory
    {
        public static NetworkObject Spawn(ulong clientId, Vector3 spawnPosition, Quaternion spawnRotation)
        {
            GameObject prefab = NetworkManager.Singleton != null
                ? NetworkManager.Singleton.NetworkConfig.PlayerPrefab
                : null;
            if (prefab == null)
            {
                GameLog.Error("Spawn", "NetworkManager 未指定 PlayerPrefab，无法生成玩家。");
                return null;
            }

            GameObject instance = Object.Instantiate(prefab, spawnPosition, spawnRotation);
            NetworkObject networkObject = instance.GetComponent<NetworkObject>();
            if (networkObject == null || networkObject.IsSpawned || !instance.TryGetComponent<PlayerHealth>(out _))
            {
                Object.Destroy(instance);
                GameLog.Error("Spawn", "PlayerPrefab 缺少 NetworkObject、PlayerHealth 或已生成。");
                return null;
            }

            networkObject.SpawnAsPlayerObject(clientId, true);
            ApplySpawnTransform(instance, spawnPosition, spawnRotation);
            return networkObject;
        }

        public static void ApplySpawnTransform(GameObject playerObj, Vector3 spawnPosition, Quaternion spawnRotation)
        {
            if (playerObj == null)
            {
                return;
            }

            CharacterController characterController = playerObj.GetComponent<CharacterController>();
            bool wasEnabled = characterController != null && characterController.enabled;
            if (characterController != null)
            {
                characterController.enabled = false;
            }

            playerObj.transform.SetPositionAndRotation(spawnPosition, spawnRotation);

            if (characterController != null)
            {
                characterController.enabled = wasEnabled;
            }
        }
    }
}
