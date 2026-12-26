using UnityEngine;

namespace Infrastructure
{
    [CreateAssetMenu(menuName = "FPS/Events/Match Phase")]
    public sealed class MatchPhaseEvent : GameEvent<MatchPhaseChange>
    {
    }
}
