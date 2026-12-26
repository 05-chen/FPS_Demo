using Infrastructure;
using UnityEngine;

namespace Config
{
    /// <summary>
    /// 运行时配置目录。优先 Inspector 显式覆盖，其次 Resources 默认 SO，缺失时记录资源和调用方。
    /// </summary>
    public static class GameConfigCatalog
    {
        const string MatchResourcePath = "Configs/MatchConfig";
        const string TeamSpawnResourcePath = "Configs/TeamSpawnConfig";
        const string WeaponResourcePath = "Configs/WeaponConfig";
        const string PlayerResourcePath = "Configs/PlayerConfig";
        const string SceneFlowResourcePath = "Configs/SceneFlowConfig";
        const string MapResourcePath = "Configs/GameplayMap";
        const string PlayerSetResourcePath = "Configs/GameplayPlayers";
        const string SpawnZoneSetResourcePath = "Configs/GameplaySpawnZones";
        const string EventsResourcePath = "Configs/GameplayEvents";

        static MatchConfig _match;
        static TeamSpawnConfig _teamSpawn;
        static WeaponConfig _weapon;
        static PlayerConfig _player;
        static SceneFlowConfig _sceneFlow;
        static MapConfig _map;
        static PlayerRuntimeSet _players;
        static SpawnZoneRuntimeSet _spawnZones;
        static GameplayEvents _events;
        static bool _loaded;

        public static MatchConfig Match
        {
            get
            {
                EnsureLoaded();
                return _match;
            }
        }

        public static TeamSpawnConfig TeamSpawn
        {
            get
            {
                EnsureLoaded();
                return _teamSpawn;
            }
        }

        public static WeaponConfig Weapon
        {
            get
            {
                EnsureLoaded();
                return _weapon;
            }
        }

        public static PlayerConfig Player
        {
            get
            {
                EnsureLoaded();
                return _player;
            }
        }

        public static SceneFlowConfig SceneFlow
        {
            get
            {
                EnsureLoaded();
                return _sceneFlow;
            }
        }

        public static MapConfig Map
        {
            get
            {
                EnsureLoaded();
                return _map;
            }
        }

        public static PlayerRuntimeSet Players
        {
            get
            {
                EnsureLoaded();
                return _players;
            }
        }

        public static SpawnZoneRuntimeSet SpawnZones
        {
            get
            {
                EnsureLoaded();
                return _spawnZones;
            }
        }

        public static GameplayEvents Events
        {
            get
            {
                EnsureLoaded();
                return _events;
            }
        }

        /// <summary>显式覆盖优先；没有覆盖时用目录里的默认 SO。两者都空则报错并带上资源路径和调用方。</summary>
        public static T Resolve<T>(T explicitOverride, T catalogValue, string resourcePath, string caller)
            where T : class
        {
            if (explicitOverride != null)
            {
                return explicitOverride;
            }

            if (catalogValue != null)
            {
                return catalogValue;
            }

            GameLog.Error(
                "Config",
                "缺少配置 Resources/" + resourcePath + "，调用方=" + caller + "。");
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _players?.Clear();
            _spawnZones?.Clear();
            _map?.Sectors?.Clear();
            ClearEventListeners(_events);
            _match = null;
            _teamSpawn = null;
            _weapon = null;
            _player = null;
            _sceneFlow = null;
            _map = null;
            _players = null;
            _spawnZones = null;
            _events = null;
            _loaded = false;
        }

        static void EnsureLoaded()
        {
            if (_loaded)
            {
                return;
            }

            _loaded = true;
            _match = LoadOrMemoryDefault<MatchConfig>(MatchResourcePath);
            _teamSpawn = LoadOrMemoryDefault<TeamSpawnConfig>(TeamSpawnResourcePath);
            _weapon = LoadOrMemoryDefault<WeaponConfig>(WeaponResourcePath);
            _player = LoadOrMemoryDefault<PlayerConfig>(PlayerResourcePath);
            _sceneFlow = LoadOrMemoryDefault<SceneFlowConfig>(SceneFlowResourcePath);
            _map = Resources.Load<MapConfig>(MapResourcePath);
            _players = Resources.Load<PlayerRuntimeSet>(PlayerSetResourcePath);
            _spawnZones = Resources.Load<SpawnZoneRuntimeSet>(SpawnZoneSetResourcePath);
            _events = Resources.Load<GameplayEvents>(EventsResourcePath);

            if (_map == null)
            {
                GameLog.Error("Config", "未找到 Resources/Configs/GameplayMap，调用方=GameConfigCatalog。战区登记和胜负判定无法读取地图配置。");
            }

            if (_players == null)
            {
                GameLog.Error("Config", "未找到 Resources/Configs/GameplayPlayers，调用方=GameConfigCatalog。玩家登记无法工作。");
            }

            if (_spawnZones == null)
            {
                GameLog.Error("Config", "未找到 Resources/Configs/GameplaySpawnZones，调用方=GameConfigCatalog。出生区域将回退到 SpawnManager 列表。");
            }

            if (_events == null)
            {
                GameLog.Error("Config", "未找到 Resources/Configs/GameplayEvents，调用方=GameConfigCatalog。阶段、结算、生命、选阵营和断线通知无法广播。");
            }
        }

        static T LoadOrMemoryDefault<T>(string resourcePath) where T : ScriptableObject
        {
            T loaded = Resources.Load<T>(resourcePath);
            if (loaded != null)
            {
                return loaded;
            }

            GameLog.Warn(
                "Config",
                "未找到 Resources/" + resourcePath + "，调用方=GameConfigCatalog，使用内存默认值。");
            return ScriptableObject.CreateInstance<T>();
        }

        static void ClearEventListeners(GameplayEvents events)
        {
            if (events == null)
            {
                return;
            }

            events.MatchPhase?.ClearListeners();
            events.MatchEnded?.ClearListeners();
            events.PlayerLife?.ClearListeners();
            events.FactionSelect?.ClearListeners();
            events.ClientDisconnected?.ClearListeners();
        }
    }
}
