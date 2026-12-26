using World;

namespace Infrastructure
{
    /// <summary>只读比赛状态。业务请求仍走原有服务端方法，不通过事件返回结果。</summary>
    public interface IMatchState
    {
        MatchRoundPhase Phase { get; }
        uint RoundId { get; }
        bool IsMatchOver { get; }
        float RemainingSeconds { get; }
    }
}
