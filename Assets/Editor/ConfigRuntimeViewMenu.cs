#if UNITY_EDITOR
using Config;
using UnityEditor;
using UnityEngine;
using World;

/// <summary>展示配置来源和当前运行值，并可重新加载目录。</summary>
public static class ConfigRuntimeViewMenu
{
    [MenuItem("Tools/FPS/Diagnose/Config Runtime View", false, 31)]
    public static void ShowConfigRuntimeView()
    {
        MatchGameManager match = MatchGameManager.Instance;
        MatchConfig explicitOverride = null;
        string source = GameConfigCatalog.DescribeMatchSource(explicitOverride);
        MatchConfig config = GameConfigCatalog.Match;
        Debug.Log(
            "[FPS/Config] source=" + source
            + " duration=" + (config != null ? config.MatchDurationSeconds.ToString("F0") : "-")
            + " postMatchWait=" + (config != null ? config.PostMatchWaitSeconds.ToString("F1") : "-")
            + " spawnWait=" + (config != null ? config.SpawnManagerReadyWaitSeconds.ToString("F1") : "-")
            + " runtimeTimer=" + (match != null && match.IsSpawned ? match.MatchTimer.Value.ToString("F0") : "-"));
    }

    [MenuItem("Tools/FPS/Diagnose/Reload Game Configs", false, 32)]
    public static void ReloadGameConfigs()
    {
        GameConfigCatalog.Reload();
        Debug.Log("[FPS/Config] 已重新加载配置目录。");
    }
}
#endif
