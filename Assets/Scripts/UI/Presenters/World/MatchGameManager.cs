using Config;
using Core;
using Infrastructure;
using Match;
using System;
using System.Collections;
using UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace World
{
    /// <summary>
    /// 局内倒计时与胜负结算（服务端权威）。推平：占领对方总部；限时：比占领数。
    /// 回合阶段写入统一走 <see cref="ServerSetRoundPhase"/>（经 MatchStateMachine 校验）。
    /// </summary>
    public class MatchGameManager : NetworkBehaviour, IMatchState
    {
        public static MatchGameManager Instance { get; private set; }

        /// <summary>阶段变化（含主机）。UI 应订阅此事件，勿猜测当前阶段。</summary>
        public static event Action<MatchRoundPhase, MatchRoundPhase> RoundPhaseChanged;

        public static bool IsMatchOver =>
            Instance != null && Instance.IsSpawned && Instance.MatchEnded.Value;

        public static MatchRoundPhase CurrentPhase =>
            Instance != null && Instance.IsSpawned
                ? Instance.RoundPhase.Value
                : MatchRoundPhase.None;

        /// <summary>结算中 / 等待下一局 / 准备下一局：禁止生成玩家、禁止 TryStartMatch 开旧局。</summary>
        public static bool IsPostMatchBlocked =>
            MatchRoundPhaseRules.IsPostMatchBlocked(CurrentPhase);

        /// <summary>允许连接但只能等待：结算中或结算等待计时中。</summary>
        public static bool IsPostMatchWaitingPhase =>
            MatchRoundPhaseRules.IsPostMatchWaitingPhase(CurrentPhase);

        /// <summary>
        /// 这一局还在打：倒计时没结束，且红或蓝仍占着至少一个点。
        /// 客户端断线重连时用它判断，不能把进度清掉。
        /// </summary>
        public bool IsRoundStillActive =>
            IsSpawned
            && !MatchEnded.Value
            && RoundPhase.Value == MatchRoundPhase.Playing
            && RemainingSeconds > 0f
            && SectorManager.AnySideHoldsPoint();

        [Header("配置（可空，空则用 Resources/Configs/MatchConfig）")]
        [SerializeField] MatchConfig matchConfigOverride;

        [Header("地图（可空，空则用 Resources/Configs/GameplayMap）")]
        [SerializeField] MapConfig _map;

        [Header("倒计时（无配置时的 Inspector 兜底）")]
        [SerializeField] float matchDurationSeconds = 900f;

        public readonly NetworkVariable<float> MatchTimer = new NetworkVariable<float>(
            900f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        /// <summary>对局进行中的服务器截止时间；0 表示尚未开表或已经停表。</summary>
        public readonly NetworkVariable<double> MatchDeadline = new NetworkVariable<double>(
            0d,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<bool> MatchEnded = new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<TeamId> WinningTeam = new NetworkVariable<TeamId>(
            TeamId.None,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<bool> MatchEndedBySweep = new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<MatchRoundPhase> RoundPhase = new NetworkVariable<MatchRoundPhase>(
            MatchRoundPhase.None,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<uint> RoundId = new NetworkVariable<uint>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public static uint CurrentRoundId => Instance != null && Instance.IsSpawned ? Instance.RoundId.Value : 0;

        public MatchRoundPhase Phase => IsSpawned ? RoundPhase.Value : MatchRoundPhase.None;
        public uint RoundIdValue => CurrentRoundId;
        uint IMatchState.RoundId => RoundIdValue;
        bool IMatchState.IsMatchOver => IsSpawned && MatchEnded.Value;
        uint _dismissedRound;
        Coroutine _matchEndBootstrap;
        SectorRuntimeSet _boundSectors;
        readonly System.Collections.Generic.List<SectorManager> _sectorScratch =
            new System.Collections.Generic.List<SectorManager>();

        /// <summary>当前地图配置。HUD 和胜负判定都从这里读总部与战线顺序。</summary>
        public MapConfig Map => _map != null ? _map : GameConfigCatalog.Map;

        /// <summary>当前地图已生成战区的运行时登记表。</summary>
        public SectorRuntimeSet Sectors => Map != null ? Map.Sectors : null;

        /// <summary>客户端按截止时间计算剩余秒数；选阵营阶段返回尚未开表的时长。</summary>
        public float RemainingSeconds
        {
            get
            {
                if (!IsSpawned || MatchEnded.Value)
                {
                    return 0f;
                }

                if (RoundPhase.Value != MatchRoundPhase.Playing || MatchDeadline.Value <= 0d)
                {
                    return Mathf.Max(0f, MatchTimer.Value);
                }

                NetworkManager network = NetworkManager.Singleton;
                if (network == null)
                {
                    return Mathf.Max(0f, MatchTimer.Value);
                }

                return Mathf.Max(0f, (float)(MatchDeadline.Value - network.ServerTime.Time));
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            RoundPhaseChanged = null;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            Instance = this;
            RoundPhase.OnValueChanged += OnRoundPhaseNetworkChanged;
            BindSectorOwnership();
            if (IsClient)
            {
                MatchEnded.OnValueChanged += OnMatchEndedChanged;
                _matchEndBootstrap = StartCoroutine(BootstrapMatchEnd());
            }

            // 局内状态只允许由 ServerHandleMatchEntry/ServerBeginNewRound 初始化。
            // OnNetworkSpawn 可能因场景重载或网络生命周期重复执行，不能在这里清状态。
        }

        IEnumerator BootstrapMatchEnd()
        {
            // 等待 NetworkVariable 初始快照和玩家对象恢复完成。
            yield return null;
            while (IsSpawned && MatchEnded.Value && IsPostMatchWaitingPhase
                && !MatchEndUI.IsAwaitingDismiss && !SteamLobbyUI.IsAwaitingPostMatchAdmission
                && _dismissedRound != RoundId.Value)
            {
                // 玩家对象和回合快照可在不同的网络帧到达。
                if (HasLocalPlayerObject())
                {
                    TryShowSynchronizedMatchEnd();
                    break;
                }
                yield return null;
            }
            _matchEndBootstrap = null;
        }

        void OnMatchEndedChanged(bool previous, bool current)
        {
            if (!current)
            {
                return;
            }

            if (_matchEndBootstrap == null)
            {
                _matchEndBootstrap = StartCoroutine(BootstrapMatchEnd());
            }
        }

        void OnRoundPhaseNetworkChanged(MatchRoundPhase previous, MatchRoundPhase current)
        {
            RoundPhaseChanged?.Invoke(previous, current);
            GameConfigCatalog.Events?.MatchPhase?.Raise(new MatchPhaseChange(previous, current));
            OnRoundPhaseChanged(previous, current);
        }

        void OnRoundPhaseChanged(MatchRoundPhase previous, MatchRoundPhase current)
        {
            if (current == MatchRoundPhase.FactionSelection
                || current == MatchRoundPhase.Playing
                || current == MatchRoundPhase.PreparingNextRound)
            {
                UI.Presenters.MatchEndPresenter.ForceHide();
            }

            if (current == MatchRoundPhase.PostMatchWaiting
                || current == MatchRoundPhase.PreparingNextRound)
            {
                if (SteamLobbyUI.IsAwaitingPostMatchAdmission)
                {
                    UI.Presenters.MatchEndPresenter.ForceHide();
                }
            }
        }

        void TryShowSynchronizedMatchEnd()
        {
            if (!MatchEnded.Value || MatchEndUI.IsAwaitingDismiss)
            {
                return;
            }

            // 结算后新加入的客户端只看等待提示，不能落入已结束对局的结算 UI。
            if (SteamLobbyUI.IsAwaitingPostMatchAdmission || !HasLocalPlayerObject())
            {
                return;
            }

            if (!IsPostMatchWaitingPhase || _dismissedRound == RoundId.Value)
            {
                return;
            }

            UI.Presenters.MatchEndPresenter.Show(WinningTeam.Value, MatchEndedBySweep.Value);
            GameLog.Info("Match", "根据同步状态恢复结算界面 winner=" +
                WinningTeam.Value + " sweep=" + MatchEndedBySweep.Value);
        }

        static bool HasLocalPlayerObject()
        {
            NetworkManager network = NetworkManager.Singleton;
            return network != null
                && network.LocalClient != null
                && network.LocalClient.PlayerObject != null
                && network.LocalClient.PlayerObject.TryGetComponent(out PlayerHealth health)
                && MatchRules.CanShowResult(CurrentPhase, CurrentRoundId,
                    health.ParticipatingRound.Value, Instance._dismissedRound);
        }

        /// <summary>
        /// 主机权威的进场判定。只有主机新开一局才重置进度和倒计时；
        /// 对局还在时（例如非主机退出再进）一律保留。
        /// </summary>
        public static bool ServerHandleMatchEntry(bool hostOpenedNewRound)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            {
                return false;
            }

            if (!hostOpenedNewRound)
            {
                if (Instance != null && Instance.IsRoundStillActive)
                {
                    GameLog.Info("Match", "对局未结束，保留占领进度与倒计时。");
                }

                return true;
            }

            if (Instance == null || !Instance.IsSpawned || !Instance.ServerBeginNewRound())
            {
                GameLog.Warn("Match", "主机新开一局失败，未重置据点或回合状态。");
                return false;
            }

            SectorManager.ServerResetAllForNewMatch();
            Instance.NotifyMatchResetClientRpc();

            GameLog.Info("Match", "主机新开一局，占领进度与倒计时已重置。");
            return true;
        }

        /// <summary>
        /// 服务器设置回合阶段。经 <see cref="MatchStateMachine"/> 校验；非法转换记 Warn 并拒绝。
        /// </summary>
        /// <returns>是否已写入（含同阶段幂等视为成功）。</returns>
        public bool ServerSetRoundPhase(MatchRoundPhase phase)
        {
            if (!IsServer || !IsSpawned)
            {
                return false;
            }

            MatchRoundPhase from = RoundPhase.Value;
            if (from == phase)
            {
                return true;
            }

            if (!MatchStateMachine.TryTransition(from, phase, out string rejectReason))
            {
                GameLog.Warn("Match", "非法 RoundPhase 转换被拒绝：" + rejectReason);
                return false;
            }

            RoundPhase.Value = phase;
            GameLog.Info("Match", "RoundPhase " + from + " -> " + phase);
            return true;
        }

        /// <summary>通知所有客户端清掉顶栏缓存，避免还画着上一局的 SectorManager。</summary>
        [ClientRpc]
        public void NotifyMatchResetClientRpc()
        {
            UI.SectorHUDUI.InvalidateManagerCache();
            UI.Presenters.MatchEndPresenter.ForceHide();
            GameLog.Info("Match", "客户端已收到开局重置通知。");
        }

        /// <summary>主机新开一局时清倒计时和胜负标记，否则占点 Update 会一直停着。</summary>
        public bool ServerBeginNewRound()
        {
            if (!IsServer || !IsSpawned)
            {
                return false;
            }

            if (RoundPhase.Value != MatchRoundPhase.None && RoundPhase.Value != MatchRoundPhase.PreparingNextRound)
            {
                GameLog.Warn("Match", "ServerBeginNewRound 阶段转换失败，保持当前全局状态：" + RoundPhase.Value);
                return false;
            }

            if (!ServerSetRoundPhase(MatchRoundPhase.FactionSelection))
            {
                return false;
            }

            RoundId.Value++;
            MatchEnded.Value = false;
            MatchTimer.Value = ResolveMatchDurationSeconds();
            MatchDeadline.Value = 0d;
            WinningTeam.Value = TeamId.None;
            MatchEndedBySweep.Value = false;
            GameLog.Info("Match", "对局计时开始 " + MatchTimer.Value.ToString("F0") + " 秒（待选阵营）");
            return true;
        }

        float ResolveMatchDurationSeconds()
        {
            if (matchConfigOverride != null)
            {
                return matchConfigOverride.MatchDurationSeconds;
            }

            if (GameConfigCatalog.Match != null)
            {
                return GameConfigCatalog.Match.MatchDurationSeconds;
            }

            return Mathf.Max(1f, matchDurationSeconds);
        }

        /// <summary>至少一名玩家已生成后进入 Playing。</summary>
        public void ServerEnterPlayingIfSelecting()
        {
            if (!IsServer || !IsSpawned)
            {
                return;
            }

            if (RoundPhase.Value == MatchRoundPhase.FactionSelection
                || RoundPhase.Value == MatchRoundPhase.None)
            {
                if (ServerSetRoundPhase(MatchRoundPhase.Playing))
                {
                    ServerStartMatchClock();
                    TryEndBySweep();
                }
            }
        }

        /// <summary>进入对战后才写入截止时间，选阵营期间不扣时。</summary>
        void ServerStartMatchClock()
        {
            if (!IsServer || !IsSpawned)
            {
                return;
            }

            NetworkManager network = NetworkManager.Singleton;
            if (network == null)
            {
                GameLog.Error("Match", "无法启动比赛计时：NetworkManager 为空。");
                return;
            }

            float duration = MatchTimer.Value > 0f ? MatchTimer.Value : ResolveMatchDurationSeconds();
            MatchTimer.Value = duration;
            MatchDeadline.Value = network.ServerTime.Time + duration;
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            MatchEnded.OnValueChanged -= OnMatchEndedChanged;
            RoundPhase.OnValueChanged -= OnRoundPhaseNetworkChanged;
            UnbindSectorOwnership();
            if (_matchEndBootstrap != null)
            {
                StopCoroutine(_matchEndBootstrap);
                _matchEndBootstrap = null;
            }

            base.OnNetworkDespawn();
        }

        public override void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            MatchEnded.OnValueChanged -= OnMatchEndedChanged;
            RoundPhase.OnValueChanged -= OnRoundPhaseNetworkChanged;
            UnbindSectorOwnership();
            if (_matchEndBootstrap != null)
            {
                StopCoroutine(_matchEndBootstrap);
                _matchEndBootstrap = null;
            }

            base.OnDestroy();
        }

        void Update()
        {
            if (!IsServer || !IsSpawned || MatchEnded.Value)
            {
                return;
            }

            // 选阵营阶段已重置计时器，但未开打前不扣时间，避免等人时耗尽。
            if (RoundPhase.Value != MatchRoundPhase.Playing)
            {
                return;
            }

            if (!MatchEnded.Value && RemainingSeconds <= 0f)
            {
                EndByTimeout();
            }
        }

        void BindSectorOwnership()
        {
            UnbindSectorOwnership();
            _boundSectors = Sectors;
            if (_boundSectors != null)
            {
                _boundSectors.OwnershipChanged += OnSectorOwnershipChanged;
            }
        }

        void UnbindSectorOwnership()
        {
            if (_boundSectors == null)
            {
                return;
            }

            _boundSectors.OwnershipChanged -= OnSectorOwnershipChanged;
            _boundSectors = null;
        }

        void OnSectorOwnershipChanged()
        {
            if (!IsServer || !IsSpawned || MatchEnded.Value
                || RoundPhase.Value != MatchRoundPhase.Playing)
            {
                return;
            }

            TryEndBySweep();
        }

        void TryEndBySweep()
        {
            MapConfig map = Map;
            SectorRuntimeSet sectors = Sectors;
            if (map == null || sectors == null)
            {
                GameLog.Warn("Match", "推平判定缺少地图配置或战区登记表。");
                return;
            }

            SectorManager redHq = sectors.Find(map.RedHQ);
            SectorManager blueHq = sectors.Find(map.BlueHQ);
            TeamId ownerRedHq = redHq != null && redHq.IsSpawned ? redHq.OwnerTeam.Value : TeamId.None;
            TeamId ownerBlueHq = blueHq != null && blueHq.IsSpawned ? blueHq.OwnerTeam.Value : TeamId.None;
            TeamId winner = MatchOutcomeRules.EvaluateSweep(ownerRedHq, ownerBlueHq);
            if (!TeamIdUtil.IsPlayable(winner))
            {
                return;
            }

            Conclude(winner, true);
        }

        void EndByTimeout()
        {
            CountOwnedSectors(out int redOwned, out int blueOwned);
            TeamId winner = MatchOutcomeRules.EvaluateTimeout(redOwned, blueOwned);
            Conclude(winner, false);
        }

        void CountOwnedSectors(out int redOwned, out int blueOwned)
        {
            redOwned = 0;
            blueOwned = 0;
            SectorRuntimeSet sectors = Sectors;
            if (sectors == null)
            {
                GameLog.Warn("Match", "限时结算缺少战区登记表。");
                return;
            }

            sectors.CopyTo(_sectorScratch);
            for (int i = 0; i < _sectorScratch.Count; i++)
            {
                SectorManager manager = _sectorScratch[i];
                if (manager == null || !manager.IsSpawned)
                {
                    continue;
                }

                if (manager.OwnerTeam.Value == TeamId.Red)
                {
                    redOwned++;
                }
                else if (manager.OwnerTeam.Value == TeamId.Blue)
                {
                    blueOwned++;
                }
            }
        }

        void Conclude(TeamId winner, bool isSweep)
        {
            if (!IsServer || !IsSpawned || MatchEnded.Value)
            {
                return;
            }

            if (!ServerSetRoundPhase(MatchRoundPhase.MatchEnded)) return;
            MatchTimer.Value = 0f;
            MatchDeadline.Value = 0d;
            WinningTeam.Value = winner;
            MatchEndedBySweep.Value = isSweep;
            MatchEnded.Value = true;
            GameConfigCatalog.Events?.MatchEnded?.Raise(new MatchEndNotice(winner, isSweep, RoundId.Value));

            string reason = isSweep ? "推平" : "限时";
            string winnerName = TeamIdUtil.IsPlayable(winner) ? TeamIdUtil.DisplayName(winner) : "平局";
            GameLog.Info("Match", "对局结束 [" + reason + "] 胜者=" + winnerName);
            AnnounceMatchEndClientRpc(RoundId.Value);

            if (SteamLobbySession.Instance != null)
            {
                SteamLobbySession.Instance.ServerOnMatchEnded();
            }
        }

        public void SendMatchEndStateToClient(ulong clientId)
        {
            if (!IsServer || !IsSpawned || !MatchEnded.Value)
            {
                return;
            }

            // 结算后新加入者走等待提示，不发旧局结算播报。
            if (!IsPostMatchWaitingPhase || !SteamLobbySession.IsParticipant(clientId))
            {
                return;
            }

            ClientRpcParams target = new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }
            };
            AnnounceMatchEndClientRpc(RoundId.Value, target);
        }

        /// <summary>仅提示重读本回合快照；通知早于快照时由同步回调恢复。</summary>
        [ClientRpc]
        void AnnounceMatchEndClientRpc(uint roundId, ClientRpcParams rpcParams = default)
        {
            if (roundId == RoundId.Value) TryShowSynchronizedMatchEnd();
        }

        /// <summary>
        /// 结算界面被点击。只切换 UI，保持 NGO 连接与 Steam 大厅不动。
        /// 对局结束不等于退出房间：断网只允许由暂停菜单的「退出到大厅」触发。
        /// </summary>
        public static void NotifyMatchEndDismissed()
        {
            if (Instance != null) Instance._dismissedRound = CurrentRoundId;
            if (SteamLobbyUI.Instance != null)
            {
                SteamLobbyUI.Instance.EnterPostMatchWaiting();
                return;
            }

            //单机练习没有会话，退回练习场景是安全的(没有远端会因此掉线)
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                NetworkManager.Singleton.Shutdown();
            }

            SceneManager.LoadScene(GameScenes.OfflinePractice);
        }

        /// <summary>Debug：立刻按限时规则结算。</summary>
        public void DebugExpireTimer()
        {
            if (!IsServer || !IsSpawned || MatchEnded.Value)
            {
                return;
            }

            EndByTimeout();
        }

        /// <summary>Debug：把对方 HQ 写成己方并触发推平。</summary>
        public void DebugForceSweep(TeamId winner)
        {
            if (!IsServer || !IsSpawned || RoundPhase.Value != MatchRoundPhase.Playing
                || MatchEnded.Value || !TeamIdUtil.IsPlayable(winner))
            {
                return;
            }

            MapConfig map = Map;
            string hqId = winner == TeamId.Red ? map?.BlueHQ : map?.RedHQ;
            SectorManager hq = !string.IsNullOrEmpty(hqId) ? Sectors?.Find(hqId) : null;
            if (hq != null)
            {
                hq.DebugSetCaptureState(winner == TeamId.Red ? 1f : -1f, winner, false);
            }

            Conclude(winner, true);
        }
    }
}
