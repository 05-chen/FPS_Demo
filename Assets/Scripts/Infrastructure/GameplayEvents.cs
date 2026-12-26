using System;
using Core;
using UnityEngine;
using World;

namespace Infrastructure
{
    public readonly struct MatchPhaseChange
    {
        public readonly MatchRoundPhase Previous;
        public readonly MatchRoundPhase Current;

        public MatchPhaseChange(MatchRoundPhase previous, MatchRoundPhase current)
        {
            Previous = previous;
            Current = current;
        }
    }

    public readonly struct MatchEndNotice
    {
        public readonly TeamId Winner;
        public readonly bool Sweep;
        public readonly uint RoundId;

        public MatchEndNotice(TeamId winner, bool sweep, uint roundId)
        {
            Winner = winner;
            Sweep = sweep;
            RoundId = roundId;
        }
    }

    public readonly struct PlayerLifeChange
    {
        public readonly ulong ClientId;
        public readonly PlayerLifeState Previous;
        public readonly PlayerLifeState Current;

        public PlayerLifeChange(ulong clientId, PlayerLifeState previous, PlayerLifeState current)
        {
            ClientId = clientId;
            Previous = previous;
            Current = current;
        }
    }

    public readonly struct FactionSelectRequest
    {
        public readonly bool PostMatch;
        public readonly bool Visible;
        public readonly bool WaitingOnly;

        public FactionSelectRequest(bool postMatch, bool visible = true, bool waitingOnly = false)
        {
            PostMatch = postMatch;
            Visible = visible;
            WaitingOnly = waitingOnly;
        }
    }

    /// <summary>把本局会用到的事件通道收在一份资源里，避免各处各自 Resources.Load。</summary>
    [CreateAssetMenu(menuName = "FPS/Events/Gameplay Events")]
    public sealed class GameplayEvents : ScriptableObject
    {
        [SerializeField] MatchPhaseEvent _matchPhase;
        [SerializeField] MatchEndedEvent _matchEnded;
        [SerializeField] PlayerLifeEvent _playerLife;
        [SerializeField] FactionSelectEvent _factionSelect;
        [SerializeField] ClientDisconnectedEvent _clientDisconnected;

        public MatchPhaseEvent MatchPhase => _matchPhase;
        public MatchEndedEvent MatchEnded => _matchEnded;
        public PlayerLifeEvent PlayerLife => _playerLife;
        public FactionSelectEvent FactionSelect => _factionSelect;
        public ClientDisconnectedEvent ClientDisconnected => _clientDisconnected;
    }

    /// <summary>把 Action 接到类型化通道上。每个订阅者自己持有，禁用时必须 Detach。</summary>
    public sealed class GameEventHandler<T> : IGameEventListener<T>
    {
        readonly Action<T> _handler;

        public GameEventHandler(Action<T> handler)
        {
            _handler = handler ?? throw new ArgumentNullException(nameof(handler));
        }

        public void OnEventRaised(T value) => _handler(value);
    }
}
