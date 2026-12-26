using UnityEngine;

namespace Infrastructure
{
    [CreateAssetMenu(menuName = "FPS/Events/Faction Select")]
    public sealed class FactionSelectEvent : GameEvent<FactionSelectRequest>
    {
    }
}
