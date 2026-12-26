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
        readonly List<SpawnZone> _zoneScratch = new List<SpawnZone>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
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
        /// 主机可直接调用。不必先查 ConnectedClients，避免单机点了按钮却静默失败。
        /// </summary>
        public bool SpawnForClient(TeamId team, ulong clientId)
        {
            if (!IsServer || !IsSpawned)
            {
                GameLog.Warn("Spawn", "生成前置条件未满足：需要服务器权限和已生成的 SpawnManager。");
                return false;
            }

            MatchRoundPhase phase = MatchGameManager.CurrentPhase;
            if (!MatchRules.AllowsPlayerSpawn(phase) || MatchGameManager.IsMatchOver)
            {
                GameLog.Warn("Spawn", "结算/准备下一局期间拒绝为 clientId=" + clientId + " 生成玩家。phase="
                    + MatchGameManager.CurrentPhase);
                return false;
            }

            if (NetworkManager.Singleton == null
                || !NetworkManager.Singleton.IsListening
                || !NetworkManager.Singleton.ConnectedClients.ContainsKey(clientId))
            {
                GameLog.Warn("Spawn", "clientId=" + clientId + " 不在当前连接列表，拒绝生成玩家。");
                return false;
            }

            if (SteamLobbySession.Instance != null
                && !SteamLobbySession.Instance.AllowsSpawn(clientId))
            {
                GameLog.Warn("Spawn", "clientId=" + clientId + " 无对局生成资格，拒绝生成。");
                return false;
            }

            if (!TeamIdUtil.IsPlayable(team))
            {
                GameLog.Warn("Spawn", "无法为未选择的阵营生成玩家。");
                return false;
            }

            BoxCollider targetZone = GetRandomSpawnZone(team);
            if (targetZone == null)
            {
                GameLog.Warn("Spawn", "没有配置对应阵营的出生区域。");
                return false;
            }

            Vector3 spawnPosition = GetRandomPointInZone(targetZone);
            Quaternion spawnRotation = targetZone.transform.rotation;

            NetworkObject playerNet = null;
            if (NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out var client))
            {
                playerNet = client.PlayerObject;
            }

            if (playerNet == null)
            {
                playerNet = SpawnPlayerForClient(clientId, spawnPosition, spawnRotation);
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

            ClientRpcParams targetClient = new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }
            };

            if (health.IsDead) health.Revive();
            NotifyPlayerSpawnedClientRpc((int)team, spawnPosition, spawnRotation, targetClient);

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

        static NetworkObject SpawnPlayerForClient(ulong clientId, Vector3 spawnPosition, Quaternion spawnRotation)
        {
            GameObject prefab = NetworkManager.Singleton.NetworkConfig.PlayerPrefab;
            if (prefab == null)
            {
                Debug.LogError("[SpawnManager] NetworkManager 未指定 PlayerPrefab，无法生成玩家。");
                return null;
            }

            GameObject instance = Instantiate(prefab, spawnPosition, spawnRotation);
            NetworkObject networkObject = instance.GetComponent<NetworkObject>();
            if (networkObject == null || networkObject.IsSpawned || !instance.TryGetComponent<PlayerHealth>(out _))
            {
                Destroy(instance);
                GameLog.Error("Spawn", "PlayerPrefab 缺少 NetworkObject、PlayerHealth 或已生成。");
                return null;
            }

            networkObject.SpawnAsPlayerObject(clientId, true);
            ApplySpawnTransform(instance, spawnPosition, spawnRotation);
            return networkObject;
        }

        static void ApplySpawnTransform(GameObject playerObj, Vector3 spawnPosition, Quaternion spawnRotation)
        {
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

        /// <summary>
        /// 随机抽取阵营下属的一个复活区域
        /// </summary>
        BoxCollider GetRandomSpawnZone(TeamId team)
        {
            SpawnZoneRuntimeSet set = _spawnZones != null ? _spawnZones : GameConfigCatalog.SpawnZones;
            if (set != null && set.Count > 0)
            {
                set.CopyTo(_zoneScratch);
                int matchCount = 0;
                for (int i = 0; i < _zoneScratch.Count; i++)
                {
                    SpawnZone zone = _zoneScratch[i];
                    if (zone != null && zone.Team == team && zone.Zone != null)
                    {
                        _zoneScratch[matchCount] = zone;
                        matchCount++;
                    }
                }

                if (matchCount > 0)
                {
                    return _zoneScratch[Random.Range(0, matchCount)].Zone;
                }
            }

            List<BoxCollider> list = team == TeamId.Red
                ? redSpawnZones
                : team == TeamId.Blue
                    ? blueSpawnZones
                    : null;
            if (list == null || list.Count == 0)
            {
                return null;
            }

            return list[Random.Range(0, list.Count)];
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

            position = GetRandomPointInZone(zone);
            rotation = zone.transform.rotation;
            return true;
        }

        /// <summary>
        /// 核心算法：在指定的 BoxCollider 区域内随机生成无碰撞卡嵌的安全坐标
        /// </summary>
        private Vector3 GetRandomPointInZone(BoxCollider zoneCollider)
        {
            Bounds bounds = zoneCollider.bounds;
            Vector3 randomPoint = zoneCollider.transform.position;
            bool validPointFound = false;
            int maxAttempts = 10; // 最多尝试 10 次寻找无阻挡的安全点

            for (int i = 0; i < maxAttempts; i++)
            {
                // 在 BoxCollider 范围内的 X 和 Z 轴随机抽点
                float randomX = Random.Range(bounds.min.x, bounds.max.x);
                float randomZ = Random.Range(bounds.min.z, bounds.max.z);
                
                // Y 轴取区域底部，并抬高 0.5 米防止与地面模型穿插
                float pointY = bounds.min.y + 0.5f; 

                Vector3 candidatePoint = new Vector3(randomX, pointY, randomZ);

                // 服务端物理检测：检查半径 0.8 米球体内是否有障碍物或他人
                if (!Physics.CheckSphere(candidatePoint, 0.8f))
                {
                    randomPoint = candidatePoint;
                    validPointFound = true;
                    break;
                }
            }

            // 若 10 次检测均被占用，回退至区域中心点
            return validPointFound ? randomPoint : bounds.center;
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