using UnityEngine;

namespace Infrastructure
{
    [CreateAssetMenu(menuName = "FPS/Events/Match Ended")]
    public sealed class MatchEndedEvent : GameEvent<MatchEndNotice>
    {
    }
}
