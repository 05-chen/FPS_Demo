using UnityEngine;

namespace Infrastructure
{
    [CreateAssetMenu(menuName = "FPS/Events/Client Disconnected")]
    public sealed class ClientDisconnectedEvent : GameEvent<ulong>
    {
    }
}
