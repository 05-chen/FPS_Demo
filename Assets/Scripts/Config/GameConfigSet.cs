using Infrastructure;
using UnityEngine;
using World;

namespace Config
{
    /// <summary>一份目录资源指向按领域整理后的配置、事件和运行时集合。</summary>
    [CreateAssetMenu(fileName = "GameConfigSet", menuName = "FPS/Config/Game Config Set", order = 1)]
    public sealed class GameConfigSet : ScriptableObject
    {
        [SerializeField] MatchConfig _match;
        [SerializeField] TeamSpawnConfig _teamSpawn;
        [SerializeField] WeaponConfig _weapon;
        [SerializeField] PlayerConfig _player;
        [SerializeField] SceneFlowConfig _sceneFlow;
        [SerializeField] MapConfig _map;
        [SerializeField] PlayerRuntimeSet _players;
        [SerializeField] SpawnZoneRuntimeSet _spawnZones;
        [SerializeField] GameplayEvents _events;
        [SerializeField] SectorRuntimeSet _sectors;

        public MatchConfig Match => _match;
        public TeamSpawnConfig TeamSpawn => _teamSpawn;
        public WeaponConfig Weapon => _weapon;
        public PlayerConfig Player => _player;
        public SceneFlowConfig SceneFlow => _sceneFlow;
        public MapConfig Map => _map;
        public PlayerRuntimeSet Players => _players;
        public SpawnZoneRuntimeSet SpawnZones => _spawnZones;
        public GameplayEvents Events => _events;
        public SectorRuntimeSet Sectors => _sectors;
    }
}
