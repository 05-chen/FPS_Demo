using System.Collections.Generic;
using Config;
using Core;
using Infrastructure;
using Match;
using UI;
using Unity.Netcode;
using UnityEngine;
using World;

namespace Managers
{
    /// <summary>
    /// 进房后先不生成玩家。选完红/蓝后，才 Instantiate + SpawnAsPlayerObject。
    /// 只检查比赛阶段与资格，不推进 RoundPhase。
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class SpawnManager : NetworkBehaviour, ISpawnService
    {
        public static SpawnManager Instance { get; private set; }

        [Header("阵营复活区域 List (挂载带 BoxCollider 的 Trigger)")]
        [SerializeField] private List<BoxCollider> redSpawnZones = new List<BoxCollider>();
        [SerializeField] private List<BoxCollider> blueSpawnZones = new List<BoxCollider>();
        [SerializeField] SpawnZoneRuntimeSet _spawnZones;
        SpawnZonePicker _zonePicker;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _zonePicker = new SpawnZonePicker(_spawnZones, redSpawnZones, blueSpawnZones);
            ConfigureDelayedPlayerSpawn(NetworkManager.Singleton);
        }

        /// <summary>
        /// 必须在 StartHost / StartClient 之前调用：批准进房，但不自动生成 PlayerPrefab。
        /// </summary>
        public static void ConfigureDelayedPlayerSpawn(NetworkManager network)
        {
            if (network == null || network.IsListening)
            {
                return;
            }

            network.NetworkConfig.ConnectionApproval = true;
            network.NetworkConfig.EnableSceneManagement = true;
            if (network.ConnectionApprovalCallback == null)
            {
                network.ConnectionApprovalCallback = ApproveWithoutAutoPlayer;
            }
        }

        static void ApproveWithoutAutoPlayer(
            NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            response.Approved = true;
            response.CreatePlayerObject = false;
            response.Pending = false;
        }

        [ServerRpc(RequireOwnership = false)]
        public void SubmitFactionServerRpc(int teamValue, ServerRpcParams rpcParams = default)
        {
            TeamId team = TeamIdUtil.FromNetwork(teamValue);
            if (!TeamIdUtil.IsPlayable(team))
            {
                GameLog.Warn("Spawn", "非法阵营值：" + teamValue);
                return;
            }

            if (!MatchRules.AllowsFactionSubmit(MatchGameManager.CurrentPhase))
            {
                GameLog.Warn("Spawn", "结算等待中拒绝阵营提交 clientId="
                    + rpcParams.Receive.SenderClientId + " phase=" + MatchGameManager.CurrentPhase);
                return;
            }

            if (SteamLobbySession.Instance != null)
            {
                SteamLobbySession.Instance.OnClientChoseFaction(rpcParams.Receive.SenderClientId, team);
            }
        }

        /// <summary>
        /// 主机可直接调用。生成前检查连接、现有玩家对象和参赛资格。
        /// </summary>
        public bool SpawnForClient(TeamId team, ulong clientId)
        {
            NetworkManager network = NetworkManager.Singleton;
            bool listening = network != null && network.IsListening;
            bool clientConnected = listening && network.ConnectedClients.ContainsKey(clientId);
            bool participantAllowed = SteamLobbySession.Instance == null
                || SteamLobbySession.Instance.AllowsSpawn(clientId);
            if (!SpawnEligibilityRules.CanSpawn(
                    IsServer,
                    IsSpawned,
                    MatchGameManager.CurrentPhase,
                    MatchGameManager.IsMatchOver,
                    listening,
                    clientConnected,
                    participantAllowed,
                    TeamIdUtil.IsPlayable(team)))
            {
                GameLog.Warn("Spawn", "生成前置条件未满足 clientId=" + clientId
                    + " phase=" + MatchGameManager.CurrentPhase);
                return false;
            }

            BoxCollider targetZone = GetRandomSpawnZone(team);
            if (targetZone == null)
            {
                GameLog.Warn("Spawn", "没有配置对应阵营的出生区域。");
                return false;
            }

            Vector3 spawnPosition = SpawnPoseSolver.GetRandomPointInZone(targetZone);
            Quaternion spawnRotation = targetZone.transform.rotation;

            NetworkObject playerNet = null;
            if (network.ConnectedClients.TryGetValue(clientId, out var client))
            {
                playerNet = client.PlayerObject;
            }

            if (!SpawnEligibilityRules.ShouldReuseExistingPlayer(playerNet != null && playerNet.IsSpawned))
            {
                playerNet = PlayerObjectFactory.Spawn(clientId, spawnPosition, spawnRotation);
                if (playerNet == null)
                {
                    return false;
                }
            }

            if (!playerNet.IsSpawned || !playerNet.TryGetComponent(out PlayerHealth health))
            {
                GameLog.Error("Spawn", "玩家对象未生成或缺少 PlayerHealth，clientId=" + clientId);
                return false;
            }

            playerNet.GetComponent<PlayerController>()?.PersistTeam(team);
            health.RememberSpawnTeam(team);
            health.ParticipatingRound.Value = MatchGameManager.CurrentRoundId;
            PlayerObjectFactory.ApplySpawnTransform(playerNet.gameObject, spawnPosition, spawnRotation);

            ClientRpcParams targetClient = new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }
            };

            NotifyPlayerSpawnedClientRpc((int)team, spawnPosition, spawnRotation, targetClient);
            if (health.IsDead)
            {
                health.Revive();
            }

            return true;
        }

        public void RequestFactionSelectForClient(ulong clientId)
        {
            if (!IsServer)
            {
                return;
            }

            ClientRpcParams targetClient = new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }
            };
            ShowFactionSelectClientRpc(targetClient);
        }

        /// <summary>结算等待结束后，通知指定客户端进入下一局选阵营界面。</summary>
        public void RequestPostMatchFactionSelectForClient(ulong clientId)
        {
            if (!IsServer)
            {
                return;
            }

            ClientRpcParams targetClient = new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }
            };
            ShowPostMatchFactionSelectClientRpc(targetClient);
        }

        /// <summary>结算期间仅显示等待提示，不打开当前对局的结算/选阵营流程。</summary>
        public void RequestPostMatchWaitingForClient(ulong clientId)
        {
            if (!IsServer)
            {
                return;
            }

            ClientRpcParams targetClient = new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }
            };
            ShowPostMatchWaitingClientRpc(targetClient);
        }

        [ClientRpc]
        void ShowFactionSelectClientRpc(ClientRpcParams rpcParams = default)
        {
            GameConfigCatalog.Events?.FactionSelect?.Raise(new FactionSelectRequest(false));
            SteamLobbyUI.HideForFactionSelection();
            UI.Presenters.FactionSelectionPresenter.Show();
        }

        [ClientRpc]
        void ShowPostMatchFactionSelectClientRpc(ClientRpcParams rpcParams = default)
        {
            GameConfigCatalog.Events?.FactionSelect?.Raise(new FactionSelectRequest(true));
            SteamLobbyUI.ShowPostMatchFactionSelect();
        }

        [ClientRpc]
        void ShowPostMatchWaitingClientRpc(ClientRpcParams rpcParams = default)
        {
            SteamLobbyUI.ShowPostMatchWaiting();
        }

        /// <summary>
        /// 随机抽取阵营下属的一个复活区域
        /// </summary>
        BoxCollider GetRandomSpawnZone(TeamId team)
        {
            if (_zonePicker == null)
            {
                _zonePicker = new SpawnZonePicker(_spawnZones, redSpawnZones, blueSpawnZones);
            }

            return _zonePicker.Pick(team);
        }

        /// <summary>
        /// 供 PlayerController 虚空回收 / 阵营传送：从场景区域取点，避免预制体旧坐标。
        /// </summary>
        public bool TryGetSpawnPose(TeamId team, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            BoxCollider zone = GetRandomSpawnZone(team);
            if (zone == null)
            {
                return false;
            }

            position = SpawnPoseSolver.GetRandomPointInZone(zone);
            rotation = zone.transform.rotation;
            return true;
        }

        [ClientRpc]
        private void NotifyPlayerSpawnedClientRpc(int teamValue, Vector3 pos, Quaternion rot, ClientRpcParams rpcParams = default)
        {
            TeamId team = TeamIdUtil.FromNetwork(teamValue);
            UI.CombatStatusUI.Instance?.Hide();

            if (FactionSelectionPanel.Instance != null)
            {
                FactionSelectionPanel.Instance.OnSpawnSuccess(team, pos, rot);
            }
            else
            {
                UI.Presenters.FactionSelectionPresenter.NotifyLocalSpawnPresentationReady();
            }
        }
    }
}