using System;
using Config;
using Unity.Netcode;
using UnityEngine;
using Weapon;

public enum WeaponType
{
    Hitscan,   // 原本的射线枪
    Projectile // 新的实体弹道枪
}

public class PlayerWeapon : NetworkBehaviour
{
    [Header("Weapon Modes")]
    [SerializeField] private WeaponType currentType = WeaponType.Hitscan;

    [Header("配置")]
    [SerializeField] WeaponConfig weaponConfigOverride;
    [SerializeField] bool useLocalWeaponStats;

    [Header("Shared Settings")]
    [SerializeField] private float fireRate = 0.2f;
    [SerializeField] private Camera playerCamera;
    [SerializeField] private Transform muzzlePoint;
    [SerializeField] private AudioClip gunSound;

    [Header("Hitscan Settings")]
    [SerializeField] private float fireRange = 100f;
    [SerializeField] private int hitscanDamage = 20;
    [SerializeField] private LayerMask hitLayers = ~0;

    [Header("Projectile Settings")]
    [SerializeField] private GameObject bulletPrefab;

    [Header("后坐力")]
    [SerializeField] ProceduralRecoil proceduralRecoil;

    [Header("抛壳与枪口")]
    [SerializeField] ShellEjector shellEjector;

    float _nextFireTime;
    WeaponHitscan _hitscan;
    WeaponFirePresentation _presentation;

    public Vector2 CameraRecoilOffset =>
        proceduralRecoil != null ? proceduralRecoil.CameraRecoilOffset : Vector2.zero;

    /// <summary>本帧实际开了一枪（已过冷却）时触发，供动画层拉 Fire Trigger。</summary>
    public event Action Fired;

    /// <summary>换弹流程开始时触发；当前无完整换弹系统，由 NotifyReload 显式抛出。</summary>
    public event Action Reloaded;

    void Awake()
    {
        if (proceduralRecoil == null)
        {
            proceduralRecoil = GetComponent<ProceduralRecoil>();
            if (proceduralRecoil == null)
            {
                proceduralRecoil = GetComponentInChildren<ProceduralRecoil>(true);
            }
        }

        if (shellEjector == null)
        {
            shellEjector = GetComponent<ShellEjector>();
            if (shellEjector == null)
            {
                shellEjector = GetComponentInChildren<ShellEjector>(true);
            }
        }

        _hitscan = new WeaponHitscan(transform, hitLayers);
        _presentation = new WeaponFirePresentation(playerCamera, gunSound, proceduralRecoil, shellEjector);
        Fired += HandleFiredPresentation;
    }

    void OnDestroy()
    {
        Fired -= HandleFiredPresentation;
    }

    WeaponStats CurrentStats => WeaponStatResolver.Resolve(
        weaponConfigOverride,
        GameConfigCatalog.Weapon,
        useLocalWeaponStats,
        new WeaponStats(fireRate, fireRange, hitscanDamage),
        nameof(PlayerWeapon));

    /// <summary>
    /// NGO 仅在 NetworkObject 已 Spawn 且网络在监听时才会真正执行 ServerRpc。
    /// 单机练习的场景玩家通常未 Spawn，必须走本地权威分支。
    /// </summary>
    bool CanSendWeaponRpc =>
        IsSpawned &&
        NetworkManager.Singleton != null &&
        NetworkManager.Singleton.IsListening;

    ulong ShooterClientId =>
        IsSpawned ? OwnerClientId : 0;

    public void PerformShoot(GameplayInputState input)
    {
        if (input.HitscanSlotPressed)
        {
            currentType = WeaponType.Hitscan;
        }

        if (input.ProjectileSlotPressed)
        {
            currentType = WeaponType.Projectile;
        }

        WeaponStats stats = CurrentStats;
        if (!input.FirePressed || Time.time < _nextFireTime)
        {
            return;
        }

        _nextFireTime = Time.time + stats.FireRate;
        Fired?.Invoke();

        switch (currentType)
        {
            case WeaponType.Hitscan:
                ShootHitscan();
                break;

            case WeaponType.Projectile:
                ShootProjectile();
                break;
        }
    }

    /// <summary>
    /// 轻量换弹通知入口。完整换弹逻辑落地后可在开始换弹处改调这里。
    /// </summary>
    public void NotifyReload()
    {
        Reloaded?.Invoke();
    }

    void HandleFiredPresentation()
    {
        _presentation?.PlayLocalFire(IsSpawned, IsOwner);
    }

    void ShootHitscan()
    {
        if (playerCamera == null)
        {
            GameLog.Error("Weapon", "playerCamera 未赋值，无法射击。");
            return;
        }

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        if (CanSendWeaponRpc)
        {
            SubmitHitscanServerRpc(ray.origin, ray.direction);
        }
        else
        {
            ExecuteHitscan(ray.origin, ray.direction);
        }
    }

    [ServerRpc]
    void SubmitHitscanServerRpc(Vector3 origin, Vector3 direction)
    {
        ExecuteHitscan(origin, direction);
    }

    void ExecuteHitscan(Vector3 origin, Vector3 direction)
    {
        if (_hitscan == null)
        {
            _hitscan = new WeaponHitscan(transform, hitLayers);
        }

        if (!_hitscan.Execute(
                origin,
                direction,
                CurrentStats,
                out Vector3 point,
                out Vector3 normal,
                out bool isHeadshot))
        {
            return;
        }

        BroadcastOrSpawnHitVfx(point, normal, isHeadshot);
    }

    void BroadcastOrSpawnHitVfx(Vector3 point, Vector3 normal, bool isHeadshot)
    {
        if (CanSendWeaponRpc)
        {
            BroadcastHitVfxClientRpc(point, normal, isHeadshot);
            return;
        }

        HitEffectSpawner.EnsureInstance()?.SpawnHitEffectAt(point, normal, isHeadshot);
    }

    [ClientRpc]
    void BroadcastHitVfxClientRpc(Vector3 point, Vector3 normal, bool isHeadshot)
    {
        HitEffectSpawner.EnsureInstance()?.SpawnHitEffectAt(point, normal, isHeadshot);
    }

    void ShootProjectile()
    {
        if (playerCamera == null)
        {
            GameLog.Error("Weapon", "playerCamera 未赋值，无法射击。");
            return;
        }

        Vector3 spawnPos = muzzlePoint != null
            ? muzzlePoint.position
            : playerCamera.transform.position + playerCamera.transform.forward;
        Quaternion spawnRot = Quaternion.LookRotation(playerCamera.transform.forward);

        if (CanSendWeaponRpc)
        {
            SpawnProjectileServerRpc(spawnPos, spawnRot);
        }
        else
        {
            SpawnProjectileAuthoritative(spawnPos, spawnRot);
        }
    }

    [ServerRpc]
    void SpawnProjectileServerRpc(Vector3 position, Quaternion rotation)
    {
        SpawnProjectileAuthoritative(position, rotation);
    }

    void SpawnProjectileAuthoritative(Vector3 position, Quaternion rotation)
    {
        WeaponProjectileLauncher.Spawn(
            bulletPrefab,
            position,
            rotation,
            ShooterClientId,
            gameObject,
            CanSendWeaponRpc);
    }
}
