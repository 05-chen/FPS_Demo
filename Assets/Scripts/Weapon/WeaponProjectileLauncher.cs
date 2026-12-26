using Unity.Netcode;
using UnityEngine;

namespace Weapon
{
    /// <summary>权威生成子弹。网络 Spawn 仍由调用方在服务器上决定。</summary>
    public static class WeaponProjectileLauncher
    {
        /// <summary>生成子弹并初始化射手。失败时返回 null。</summary>
        public static GameObject Spawn(
            GameObject bulletPrefab,
            Vector3 position,
            Quaternion rotation,
            ulong shooterClientId,
            GameObject shooter,
            bool spawnOnNetwork)
        {
            if (bulletPrefab == null)
            {
                GameLog.Error("Weapon", "bulletPrefab 未赋值，无法生成子弹。");
                return null;
            }

            GameObject bulletInstance = Object.Instantiate(bulletPrefab, position, rotation);
            if (bulletInstance == null)
            {
                GameLog.Error("Weapon", "Instantiate bulletPrefab 失败。");
                return null;
            }

            if (!bulletInstance.TryGetComponent(out NetworkObject netObj))
            {
                GameLog.Error("Weapon", "bulletInstance 缺少 NetworkObject 组件。");
                Object.Destroy(bulletInstance);
                return null;
            }

            if (spawnOnNetwork)
            {
                netObj.Spawn();
            }

            if (bulletInstance.TryGetComponent(out Projectile projectile))
            {
                projectile.Initialize(shooterClientId, Vector3.zero, shooter);
            }

            return bulletInstance;
        }
    }
}
