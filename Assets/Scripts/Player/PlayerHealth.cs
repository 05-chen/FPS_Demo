using UnityEngine;
using Unity.Netcode;
using System;
using System.Collections;
using Config;
using Core;
using Enemy;
using Infrastructure;
using World;

public enum PlayerLifeState
{
    Alive = 0,
    Downed = 1,
    Dead = 2
}

public class PlayerHealth : NetworkBehaviour
{
    [Header("配置")]
    [SerializeField] PlayerConfig playerConfigOverride;
    [SerializeField] bool useLocalHealthStats;

    [Header("Health Settings")]
    [SerializeField] private int maxHealth = 100;

    [Header("生命周期")]
    [SerializeField] float bleedOutSeconds = 15f;
    [SerializeField] float deadRespawnDelay = 5f;

    public NetworkVariable<int> currentHealth = new NetworkVariable<int>(
        100,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    readonly NetworkVariable<int> _lifeState = new NetworkVariable<int>(
        (int)PlayerLifeState.Alive,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    /// <summary>0 表示尚未选择（TeamId.None）。</summary>
    readonly NetworkVariable<int> _savedSpawnTeamId = new NetworkVariable<int>(
        (int)TeamId.None,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    readonly NetworkVariable<int> _networkInjury = new NetworkVariable<int>(
        (int)InjuryState.None,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public event Action<int, int> OnHealthChanged;
    public event Action OnDeath;

    public int MaxHealth => ResolveMaxHealth();
    public PlayerLifeState LifeState => (PlayerLifeState)_lifeState.Value;
    public bool IsDead => LifeState == PlayerLifeState.Dead;
    public bool IsDowned => LifeState == PlayerLifeState.Downed;
    public float BleedOutSeconds => ResolveBleedOutSeconds();
    public float DeadRespawnDelay => ResolveDeadRespawnDelay();

    PlayerController _playerController;
    Player.PlayerStatusController _statusController;
    PlayerLifePresentation _presentation;
    Coroutine _bleedRoutine;
    public readonly NetworkVariable<uint> ParticipatingRound = new NetworkVariable<uint>(
        0, NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
    Coroutine _respawnRoutine;

    void Awake()
    {
        _playerController = GetComponent<PlayerController>();
        _statusController = GetComponent<Player.PlayerStatusController>();
        _presentation = new PlayerLifePresentation(_playerController, _statusController);
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer) MatchGameManager.RoundPhaseChanged += HandlePhaseChanged;
        currentHealth.OnValueChanged += HandleHealthChanged;
        _lifeState.OnValueChanged += HandleLifeStateChanged;
        _networkInjury.OnValueChanged += HandleNetworkInjuryChanged;

        if (IsServer)
        {
            if (_lifeState.Value == (int)PlayerLifeState.Alive)
            {
                currentHealth.Value = ResolveMaxHealth();
            }
        }

        HandleLifeStateChanged(_lifeState.Value, _lifeState.Value);
        HandleNetworkInjuryChanged(_networkInjury.Value, _networkInjury.Value);
        ApplyPresentation(IsDead);
    }

    public override void OnNetworkDespawn()
    {
        MatchGameManager.RoundPhaseChanged -= HandlePhaseChanged;
        currentHealth.OnValueChanged -= HandleHealthChanged;
        _lifeState.OnValueChanged -= HandleLifeStateChanged;
        _networkInjury.OnValueChanged -= HandleNetworkInjuryChanged;
        StopBleedOut();
        StopRespawn();
    }

    void HandleHealthChanged(int previousValue, int newValue)
    {
        OnHealthChanged?.Invoke(newValue, ResolveMaxHealth());
    }

    void HandleLifeStateChanged(int previousValue, int newValue)
    {
        PlayerLifeState state = (PlayerLifeState)newValue;
        ApplyPresentation(state == PlayerLifeState.Dead);

        if (state == PlayerLifeState.Dead && previousValue != (int)PlayerLifeState.Dead)
        {
            OnDeath?.Invoke();
        }

        GameConfigCatalog.Events?.PlayerLife?.Raise(
            new PlayerLifeChange(OwnerClientId, (PlayerLifeState)previousValue, state));

        EnsurePresentation();
        _presentation.Apply(state, IsOwner, IsSpawned, ResolveBleedOutSeconds(), ResolveDeadRespawnDelay());
    }

    void HandleNetworkInjuryChanged(int previousValue, int newValue)
    {
        EnsurePresentation();
        _presentation.ApplyNetworkInjury((InjuryState)newValue, LifeState);
    }

    bool HasDamageAuthority =>
        NetworkManager.Singleton == null ||
        !NetworkManager.Singleton.IsListening ||
        IsServer;

    public void RememberSpawnTeam(TeamId team)
    {
        if (!HasDamageAuthority || !TeamIdUtil.IsPlayable(team))
        {
            return;
        }

        _savedSpawnTeamId.Value = (int)team;
    }

    public TeamId GetSavedSpawnTeam()
    {
        TeamId saved = TeamIdUtil.FromNetwork(_savedSpawnTeamId.Value);
        if (TeamIdUtil.IsPlayable(saved))
        {
            return saved;
        }

        return _playerController != null ? _playerController.ResolveTeam() : TeamId.None;
    }

    public void TakeDamage(int damageAmount, bool instantKill = false)
    {
        if (!HasDamageAuthority) return;
        if (IsDead) return;

        // 爆头：无视剩余 HP，立即进入 Dead（黑屏读秒）。
        // 旧逻辑先扣 hitscanDamage(20)，HP>0 就 return，导致「打中头却不秒杀」。
        ApplyDamageOutcome(PlayerDamageRules.ResolveGeneric(
            LifeState,
            currentHealth.Value,
            damageAmount,
            instantKill));
    }

    /// <summary>
    /// 按命中部位处理玩家伤害。躯干命中直接进入倒地，和假人的躯干伤情规则保持一致；
    /// 服务器仍是唯一可以修改生命状态的一方。
    /// </summary>
    public void TakeDamage(int damageAmount, DetailedBodyPart hitPart)
    {
        if (!HasDamageAuthority) return;

        PlayerDamageOutcome outcome = PlayerDamageRules.Resolve(
            LifeState,
            currentHealth.Value,
            damageAmount,
            hitPart);
        if (!outcome.Applied)
        {
            return;
        }

        if (outcome.Injury != InjuryState.None && outcome.NextLifeState == PlayerLifeState.Alive)
        {
            _networkInjury.Value = (int)outcome.Injury;
            _statusController?.SetInjuryFromLifeState(outcome.Injury);
        }

        ApplyDamageOutcome(outcome);
    }

    void ApplyDamageOutcome(PlayerDamageOutcome outcome)
    {
        if (!outcome.Applied)
        {
            return;
        }

        currentHealth.Value = outcome.NextHealth;
        if (outcome.NextLifeState == PlayerLifeState.Dead)
        {
            EnterDeadState();
            return;
        }

        if (outcome.NextLifeState == PlayerLifeState.Downed)
        {
            EnterDownedState();
        }
    }

    public void KillFromBleedOut()
    {
        if (IsDead)
        {
            return;
        }

        if (!HasDamageAuthority)
        {
            if (IsSpawned && IsOwner)
            {
                GiveUpServerRpc();
            }

            return;
        }

        EnterDeadState();
    }

    [ServerRpc]
    void GiveUpServerRpc()
    {
        if (LifeState != PlayerLifeState.Downed)
        {
            return;
        }

        EnterDeadState();
    }

    public void RequestGiveUp()
    {
        if (!IsDowned || IsDead)
        {
            return;
        }

        KillFromBleedOut();
    }

    public void RequestEnterDowned()
    {
        if (IsDead || IsDowned)
        {
            return;
        }

        if (!HasDamageAuthority)
        {
            if (IsSpawned && IsOwner)
            {
                RequestDownedServerRpc();
            }

            return;
        }

        EnterDownedState();
    }

    [ServerRpc]
    void RequestDownedServerRpc()
    {
        if (IsDead || IsDowned)
        {
            return;
        }

        EnterDownedState();
    }

    /// <summary>
    /// 爆头 / 假人镜面反弹等正式即时死亡入口（不依赖 Alt+F9 调试门闩）。
    /// 会走 EnterDeadState → CombatStatusUI 黑屏读秒，与放弃救援一致。
    /// </summary>
    public void RequestInstantKill()
    {
        if (IsDead)
        {
            return;
        }

        if (!HasDamageAuthority)
        {
            if (IsSpawned && IsOwner)
            {
                RequestInstantKillServerRpc();
            }

            return;
        }

        currentHealth.Value = 0;
        EnterDeadState();
    }

    [ServerRpc]
    void RequestInstantKillServerRpc()
    {
        if (IsDead)
        {
            return;
        }

        currentHealth.Value = 0;
        EnterDeadState();
    }

    /// <summary>
    /// 服务器复活：回血、恢复控制。传送由 SpawnManager / Owner TeleportToSpawn 完成。
    /// </summary>
    public void Revive()
    {
        if (!HasDamageAuthority) return;

        StopBleedOut();
        StopRespawn();
        currentHealth.Value = ResolveMaxHealth();
        _lifeState.Value = (int)PlayerLifeState.Alive;
        _networkInjury.Value = (int)InjuryState.None;
        ApplyPresentation(false);
        _statusController?.ResetStatus();
    }

    public void DebugForceKill()
    {
        if (!DebugCommandGate.IsEnabled)
        {
            return;
        }

        if (!HasDamageAuthority)
        {
            if (IsSpawned && IsOwner)
            {
                DebugForceKillServerRpc();
            }

            return;
        }

        currentHealth.Value = 0;
        EnterDeadState();
    }

    [ServerRpc]
    void DebugForceKillServerRpc()
    {
        currentHealth.Value = 0;
        EnterDeadState();
    }

    public void DebugForceDowned()
    {
        if (!DebugCommandGate.IsEnabled)
        {
            return;
        }

        if (!HasDamageAuthority)
        {
            if (IsSpawned && IsOwner)
            {
                DebugForceDownedServerRpc();
            }

            return;
        }

        EnterDownedState();
    }

    [ServerRpc]
    void DebugForceDownedServerRpc()
    {
        EnterDownedState();
    }

    public void DebugForceRevive()
    {
        if (!DebugCommandGate.IsEnabled)
        {
            return;
        }

        if (!HasDamageAuthority)
        {
            if (IsSpawned && IsOwner)
            {
                DebugForceReviveServerRpc();
            }

            return;
        }

        if (IsDead) AutoRespawnAtFaction(ParticipatingRound.Value, IsSpawned);
        else if (!MatchGameManager.IsPostMatchBlocked) Revive();
    }

    [ServerRpc]
    void DebugForceReviveServerRpc()
    {
        if (IsDead) AutoRespawnAtFaction(ParticipatingRound.Value, IsSpawned);
        else if (!MatchGameManager.IsPostMatchBlocked) Revive();
    }

    void EnterDownedState()
    {
        if (IsDead)
        {
            return;
        }

        StopBleedOut();
        StopRespawn();
        if (currentHealth.Value > 0)
        {
            currentHealth.Value = 0;
        }

        _lifeState.Value = (int)PlayerLifeState.Downed;
        if (HasDamageAuthority)
        {
            _bleedRoutine = StartCoroutine(ServerBleedOut());
        }
    }

    IEnumerator ServerBleedOut()
    {
        yield return new WaitForSecondsRealtime(ResolveBleedOutSeconds());
        _bleedRoutine = null;
        if (LifeState == PlayerLifeState.Downed)
        {
            EnterDeadState();
        }
    }

    void EnterDeadState()
    {
        StopBleedOut();
        StopRespawn();
        if (currentHealth.Value > 0)
        {
            currentHealth.Value = 0;
        }

        _lifeState.Value = (int)PlayerLifeState.Dead;
        ApplyPresentation(true);

        if (HasDamageAuthority)
        {
            if (!MatchGameManager.IsPostMatchBlocked)
                _respawnRoutine = StartCoroutine(WaitThenAutoRespawn(ParticipatingRound.Value, IsSpawned));
        }
    }

    /// <summary>离开对战阶段时立即终止旧局的死亡与流血计时。</summary>
    void HandlePhaseChanged(MatchRoundPhase previous, MatchRoundPhase current)
    {
        if (current == MatchRoundPhase.Playing) return;
        StopBleedOut();
        StopRespawn();
    }

    IEnumerator WaitThenAutoRespawn(uint deathRound, bool networked)
    {
        yield return new WaitForSecondsRealtime(ResolveDeadRespawnDelay());
        _respawnRoutine = null;
        if (LifeState != PlayerLifeState.Dead)
        {
            yield break;
        }

        AutoRespawnAtFaction(deathRound, networked);
    }

    void AutoRespawnAtFaction(uint deathRound, bool networked)
    {
        TeamId team = GetSavedSpawnTeam();
        Managers.SpawnManager spawnManager = Managers.SpawnManager.Instance;

        var network = NetworkManager.Singleton;
        if (networked || (network != null && network.IsListening))
        {
            if (!IsServer || !IsSpawned || spawnManager == null || !spawnManager.IsSpawned
                || network == null || !network.IsListening
                || !network.ConnectedClients.TryGetValue(OwnerClientId, out var client)
                || client.PlayerObject != NetworkObject
                || !RespawnRules.CanRespawn(MatchGameManager.CurrentPhase, deathRound,
                    MatchGameManager.CurrentRoundId, IsDead, SteamLobbySession.IsParticipant(OwnerClientId),
                    SteamLobbySession.Instance != null && SteamLobbySession.Instance.IsOfflineSession))
            {
                GameLog.Warn("Respawn", "网络复活前置条件未满足，保持死亡状态。");
                return;
            }

            ulong clientId = OwnerClientId;
            if (spawnManager.SpawnForClient(team, clientId))
            {
                return;
            }

            GameLog.Warn("Respawn", "网络出生被拒绝，保持死亡状态，不执行离线传送。");
            return;
        }

        // 离线练习没有服务端 SpawnManager，保留原有回血和本地备用传送行为。
        Revive();
        NotifyOwnerTeleportFallback();
    }

    void NotifyOwnerTeleportFallback()
    {
        if (!IsSpawned)
        {
            TeleportOwnerToFallback();
            return;
        }

        ClientRpcParams targetOwner = new ClientRpcParams
        {
            Send = new ClientRpcSendParams { TargetClientIds = new[] { OwnerClientId } }
        };
        TeleportOwnerFallbackClientRpc(targetOwner);
    }

    [ClientRpc]
    void TeleportOwnerFallbackClientRpc(ClientRpcParams rpcParams = default)
    {
        TeleportOwnerToFallback();
    }

    void TeleportOwnerToFallback()
    {
        if (IsSpawned && !IsOwner)
        {
            return;
        }

        if (_playerController == null)
        {
            return;
        }

        TeamId team = GetSavedSpawnTeam();
        _playerController.TeleportToTeamSpawn(team);
    }

    void StopBleedOut()
    {
        if (_bleedRoutine == null)
        {
            return;
        }

        StopCoroutine(_bleedRoutine);
        _bleedRoutine = null;
    }

    void StopRespawn()
    {
        if (_respawnRoutine == null)
        {
            return;
        }

        StopCoroutine(_respawnRoutine);
        _respawnRoutine = null;
    }

    void ApplyPresentation(bool dead)
    {
        if (_playerController == null)
        {
            _playerController = GetComponent<PlayerController>();
        }

        _playerController?.SetDeadPresentation(dead);
    }

    void EnsurePresentation()
    {
        if (_presentation != null)
        {
            return;
        }

        if (_playerController == null)
        {
            _playerController = GetComponent<PlayerController>();
        }

        if (_statusController == null)
        {
            _statusController = GetComponent<Player.PlayerStatusController>();
        }

        _presentation = new PlayerLifePresentation(_playerController, _statusController);
    }

    PlayerConfig ResolvePlayerConfig()
    {
        if (useLocalHealthStats)
        {
            return null;
        }

        return GameConfigCatalog.Resolve(
            playerConfigOverride,
            GameConfigCatalog.Player,
            "Configs/PlayerConfig",
            nameof(PlayerHealth));
    }

    int ResolveMaxHealth()
    {
        PlayerConfig config = ResolvePlayerConfig();
        return config != null ? config.MaxHealth : Mathf.Max(1, maxHealth);
    }

    float ResolveBleedOutSeconds()
    {
        PlayerConfig config = ResolvePlayerConfig();
        return config != null ? config.BleedOutSeconds : Mathf.Max(0.1f, bleedOutSeconds);
    }

    float ResolveDeadRespawnDelay()
    {
        PlayerConfig config = ResolvePlayerConfig();
        return config != null ? config.DeadRespawnDelay : Mathf.Max(0.1f, deadRespawnDelay);
    }
}
