using UnityEngine;

namespace Infrastructure
{
    [CreateAssetMenu(menuName = "FPS/Events/Player Life")]
    public sealed class PlayerLifeEvent : GameEvent<PlayerLifeChange>
    {
    }
}
