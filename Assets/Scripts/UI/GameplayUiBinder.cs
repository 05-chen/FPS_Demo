using System.Collections;
using Config;
using Core;
using Infrastructure;
using Match;
using UI.Presenters;
using Unity.Netcode;
using UnityEngine;
using World;

namespace UI
{
    /// <summary>
    /// 界面启用时订阅事件并读取最新快照，禁用时解除订阅。
    /// 业务层只发事件，不直接点名 UI 单例。
    /// </summary>
    public sealed class GameplayUiBinder : MonoBehaviour
    {
        GameEventHandler<MatchPhaseChange> _phaseHandler;
        GameEventHandler<MatchEndNotice> _endHandler;
        GameEventHandler<PlayerLifeChange> _lifeHandler;
        GameEventHandler<FactionSelectRequest> _factionHandler;
        GameEventHandler<ulong> _disconnectHandler;
        Coroutine _restoreRoutine;

        void OnEnable()
        {
            Bind();
            RestoreFromSnapshot();
        }

        void OnDisable()
        {
            Unbind();
            if (_restoreRoutine != null)
            {
                StopCoroutine(_restoreRoutine);
                _restoreRoutine = null;
            }
        }

        void Bind()
        {
            GameplayEvents events = GameConfigCatalog.Events;
            if (events == null)
            {
                return;
            }

            _phaseHandler = new GameEventHandler<MatchPhaseChange>(OnPhaseChanged);
            _endHandler = new GameEventHandler<MatchEndNotice>(OnMatchEnded);
            _lifeHandler = new GameEventHandler<PlayerLifeChange>(OnPlayerLifeChanged);
            _factionHandler = new GameEventHandler<FactionSelectRequest>(OnFactionSelect);
            _disconnectHandler = new GameEventHandler<ulong>(OnClientDisconnected);
            events.MatchPhase?.Register(_phaseHandler);
            events.MatchEnded?.Register(_endHandler);
            events.PlayerLife?.Register(_lifeHandler);
            events.FactionSelect?.Register(_factionHandler);
            events.ClientDisconnected?.Register(_disconnectHandler);
            MatchGameManager.MatchEndDismissed += OnMatchEndDismissed;
        }

        void Unbind()
        {
            GameplayEvents events = GameConfigCatalog.Events;
            if (events != null)
            {
                events.MatchPhase?.Unregister(_phaseHandler);
                events.MatchEnded?.Unregister(_endHandler);
                events.PlayerLife?.Unregister(_lifeHandler);
                events.FactionSelect?.Unregister(_factionHandler);
                events.ClientDisconnected?.Unregister(_disconnectHandler);
            }

            MatchGameManager.MatchEndDismissed -= OnMatchEndDismissed;
            _phaseHandler = null;
            _endHandler = null;
            _lifeHandler = null;
            _factionHandler = null;
            _disconnectHandler = null;
        }

        void RestoreFromSnapshot()
        {
            RestoreLocalLifeHud();
            MatchRoundPhase phase = MatchGameManager.CurrentPhase;
            if (phase == MatchRoundPhase.FactionSelection)
            {
                OnFactionSelect(new FactionSelectRequest(false));
            }
            else if (phase == MatchRoundPhase.PostMatchWaiting && LocalMatchUiState.AwaitingPostMatchAdmission)
            {
                OnFactionSelect(new FactionSelectRequest(true, true, true));
            }

            if (_restoreRoutine == null)
            {
                _restoreRoutine = StartCoroutine(RestoreMatchEndWhenReady());
            }
        }

        IEnumerator RestoreMatchEndWhenReady()
        {
            yield return null;
            MatchGameManager match = MatchGameManager.Instance;
            while (match != null && match.IsSpawned && match.MatchEnded.Value
                && MatchRoundPhaseRules.IsPostMatchWaitingPhase(MatchGameManager.CurrentPhase)
                && !LocalMatchUiState.MatchEndAwaitingDismiss
                && !LocalMatchUiState.AwaitingPostMatchAdmission)
            {
                if (TryRestoreMatchEnd(match))
                {
                    break;
                }

                yield return null;
                match = MatchGameManager.Instance;
            }

            _restoreRoutine = null;
        }

        void OnPhaseChanged(MatchPhaseChange change)
        {
            if (change.Current == MatchRoundPhase.FactionSelection
                || change.Current == MatchRoundPhase.Playing
                || change.Current == MatchRoundPhase.PreparingNextRound)
            {
                MatchEndPresenter.ForceHide();
            }

            if ((change.Current == MatchRoundPhase.PostMatchWaiting
                    || change.Current == MatchRoundPhase.PreparingNextRound)
                && LocalMatchUiState.AwaitingPostMatchAdmission)
            {
                MatchEndPresenter.ForceHide();
            }

            if (change.Current == MatchRoundPhase.Playing)
            {
                FactionSelectionPresenter.Hide();
            }

            if (change.Current == MatchRoundPhase.FactionSelection
                || change.Current == MatchRoundPhase.PreparingNextRound)
            {
                SectorHUDUI.InvalidateManagerCache();
                MatchEndPresenter.ForceHide();
            }
        }

        void OnMatchEnded(MatchEndNotice notice)
        {
            MatchGameManager match = MatchGameManager.Instance;
            if (match != null)
            {
                TryRestoreMatchEnd(match);
            }
        }

        bool TryRestoreMatchEnd(MatchGameManager match)
        {
            bool hasParticipant = HasLocalParticipant(match);
            if (!MatchUiRestoreRules.CanRestoreMatchEnd(
                    match.MatchEnded.Value,
                    MatchGameManager.IsPostMatchWaitingPhase,
                    LocalMatchUiState.MatchEndAwaitingDismiss,
                    LocalMatchUiState.AwaitingPostMatchAdmission,
                    match.DismissedRound,
                    match.RoundId.Value,
                    hasParticipant))
            {
                return false;
            }

            MatchEndPresenter.Show(match.WinningTeam.Value, match.MatchEndedBySweep.Value);
            GameLog.Info("Match", "根据同步状态恢复结算界面 winner=" +
                match.WinningTeam.Value + " sweep=" + match.MatchEndedBySweep.Value);
            return true;
        }

        static bool HasLocalParticipant(MatchGameManager match)
        {
            NetworkManager network = NetworkManager.Singleton;
            return network != null
                && network.LocalClient != null
                && network.LocalClient.PlayerObject != null
                && network.LocalClient.PlayerObject.TryGetComponent(out PlayerHealth health)
                && MatchRules.CanShowResult(
                    MatchGameManager.CurrentPhase,
                    match.RoundId.Value,
                    health.ParticipatingRound.Value,
                    match.DismissedRound);
        }

        void OnPlayerLifeChanged(PlayerLifeChange change)
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network == null || change.ClientId != network.LocalClientId)
            {
                return;
            }

            PlayerHealth health = network.LocalClient.PlayerObject != null
                ? network.LocalClient.PlayerObject.GetComponent<PlayerHealth>()
                : null;
            float bleed = health != null ? health.BleedOutSeconds : 15f;
            float respawn = health != null ? health.DeadRespawnDelay : 5f;
            switch (change.Current)
            {
                case PlayerLifeState.Downed:
                    CombatStatusPresenter.ShowDowned(bleed);
                    break;
                case PlayerLifeState.Dead:
                    CombatStatusPresenter.ShowDead(respawn);
                    break;
                default:
                    CombatStatusPresenter.Hide();
                    break;
            }
        }

        void RestoreLocalLifeHud()
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network == null || network.LocalClient == null || network.LocalClient.PlayerObject == null)
            {
                return;
            }

            if (!network.LocalClient.PlayerObject.TryGetComponent(out PlayerHealth health))
            {
                return;
            }

            OnPlayerLifeChanged(new PlayerLifeChange(network.LocalClientId, health.LifeState, health.LifeState));
        }

        void OnFactionSelect(FactionSelectRequest request)
        {
            if (request.WaitingOnly)
            {
                SteamLobbyUI.ShowPostMatchWaiting();
                return;
            }

            if (!request.Visible)
            {
                FactionSelectionPresenter.Hide();
                return;
            }

            if (request.PostMatch)
            {
                SteamLobbyUI.ShowPostMatchFactionSelect();
                return;
            }

            SteamLobbyUI.HideForFactionSelection();
            FactionSelectionPresenter.Show();
        }

        void OnClientDisconnected(ulong clientId)
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network != null && network.IsHost)
            {
                return;
            }

            DisconnectNoticeUI.EnsureInstance().Show(SteamNetworkTransport.ConsumeDisconnectNotice());
        }

        void OnMatchEndDismissed()
        {
            SteamLobbyUI.Instance?.EnterPostMatchWaiting();
        }
    }
}
