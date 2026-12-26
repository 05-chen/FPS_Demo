#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using Config;
using Managers;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using World;

/// <summary>收集工程现状并交给 <see cref="ProjectValidationRules"/> 判定。</summary>
public static class ProjectValidationScanner
{
    const string PlayerPrefabPath = "Assets/Player/Player.prefab";
    const string GameplayMapPath = "Assets/ScriptableObjects/Configs/GameplayMap.asset";
    const string SceneFlowPath = "Assets/ScriptableObjects/Configs/SceneFlowConfig.asset";
    const string GameConfigSetPath = "Assets/Resources/Configs/GameConfigSet.asset";

    /// <summary>扫描构建场景、玩家预制体、配置和超长组件。</summary>
    public static List<ProjectValidationIssue> Scan()
    {
        var issues = new List<ProjectValidationIssue>();
        ScanConfigs(issues);
        ScanBuildScenes(issues);
        ScanPlayerPrefab(issues);
        ScanLongComponents(issues);
        ScanAssemblyCycles(issues);
        return issues;
    }

    static void ScanConfigs(List<ProjectValidationIssue> issues)
    {
        ReportMissingAsset<GameConfigSet>(GameConfigSetPath, issues);
        ReportMissingAsset<MatchConfig>("Assets/ScriptableObjects/Configs/MatchConfig.asset", issues);
        ReportMissingAsset<TeamSpawnConfig>("Assets/ScriptableObjects/Configs/TeamSpawnConfig.asset", issues);
        ReportMissingAsset<WeaponConfig>("Assets/ScriptableObjects/Configs/WeaponConfig.asset", issues);
        ReportMissingAsset<PlayerConfig>("Assets/ScriptableObjects/Configs/PlayerConfig.asset", issues);
        ReportMissingAsset<SceneFlowConfig>(SceneFlowPath, issues);
        ReportMissingAsset<MapConfig>(GameplayMapPath, issues);
        ReportMissingAsset<SectorRuntimeSet>("Assets/ScriptableObjects/RuntimeSets/GameplaySectors.asset", issues);
        ReportMissingAsset<Infrastructure.PlayerRuntimeSet>(
            "Assets/ScriptableObjects/RuntimeSets/GameplayPlayers.asset",
            issues);
        ReportMissingAsset<Infrastructure.SpawnZoneRuntimeSet>(
            "Assets/ScriptableObjects/RuntimeSets/GameplaySpawnZones.asset",
            issues);
        ReportMissingAsset<Infrastructure.GameplayEvents>(
            "Assets/ScriptableObjects/Configs/GameplayEvents.asset",
            issues);

        GameConfigSet set = AssetDatabase.LoadAssetAtPath<GameConfigSet>(GameConfigSetPath);
        if (set != null
            && (set.Match == null
                || set.TeamSpawn == null
                || set.Weapon == null
                || set.Player == null
                || set.SceneFlow == null
                || set.Map == null
                || set.Events == null
                || set.Players == null
                || set.SpawnZones == null
                || set.Sectors == null))
        {
            issues.Add(new ProjectValidationIssue(
                ProjectValidationSeverity.Error,
                "GameConfigSet 有未指定的必填引用。"));
        }
    }

    static void ScanBuildScenes(List<ProjectValidationIssue> issues)
    {
        var enabled = new HashSet<string>();
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        for (int i = 0; i < scenes.Length; i++)
        {
            if (!scenes[i].enabled || string.IsNullOrEmpty(scenes[i].path))
            {
                continue;
            }

            enabled.Add(Path.GetFileNameWithoutExtension(scenes[i].path));
        }

        SceneFlowConfig sceneFlow = AssetDatabase.LoadAssetAtPath<SceneFlowConfig>(SceneFlowPath);
        string offline = sceneFlow != null ? sceneFlow.OfflinePracticeScene : "Testcene";
        string online = sceneFlow != null ? sceneFlow.OnlineMatchScene : "Testcene_GamePlay";
        ProjectValidationRules.CheckRequiredScenes(enabled, offline, online, issues);

        MapConfig map = AssetDatabase.LoadAssetAtPath<MapConfig>(GameplayMapPath);
        for (int i = 0; i < scenes.Length; i++)
        {
            if (!scenes[i].enabled || string.IsNullOrEmpty(scenes[i].path))
            {
                continue;
            }

            ScanScene(scenes[i].path, map, issues);
        }
    }

    static void ScanScene(string scenePath, MapConfig map, List<ProjectValidationIssue> issues)
    {
        Scene scene = SceneManager.GetSceneByPath(scenePath);
        bool openedHere = false;
        if (!scene.IsValid() || !scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            openedHere = true;
        }

        try
        {
            GameObject[] roots = scene.GetRootGameObjects();
            var sectorIds = new List<string>();
            int redZones = 0;
            int blueZones = 0;
            bool foundSpawnManager = false;
            bool foundNetworkManager = false;

            for (int i = 0; i < roots.Length; i++)
            {
                ScanMissingScripts(roots[i], scenePath, issues);
                SectorManager[] sectors = roots[i].GetComponentsInChildren<SectorManager>(true);
                for (int s = 0; s < sectors.Length; s++)
                {
                    sectorIds.Add(sectors[s].SectorId);
                }

                SpawnManager[] spawnManagers = roots[i].GetComponentsInChildren<SpawnManager>(true);
                for (int s = 0; s < spawnManagers.Length; s++)
                {
                    foundSpawnManager = true;
                    redZones += spawnManagers[s].RedSpawnZoneCount;
                    blueZones += spawnManagers[s].BlueSpawnZoneCount;
                }

                NetworkManager[] networks = roots[i].GetComponentsInChildren<NetworkManager>(true);
                for (int n = 0; n < networks.Length; n++)
                {
                    foundNetworkManager = true;
                    if (networks[n].NetworkConfig.PlayerPrefab == null)
                    {
                        issues.Add(new ProjectValidationIssue(
                            ProjectValidationSeverity.Error,
                            scenePath + " 的 NetworkManager 未指定 PlayerPrefab。"));
                    }
                }
            }

            if (foundSpawnManager)
            {
                ProjectValidationRules.CheckSpawnZones(redZones, blueZones, issues);
            }

            if (sectorIds.Count > 0)
            {
                ProjectValidationRules.CheckDuplicateIds(sectorIds, issues);
                if (map != null)
                {
                    ProjectValidationRules.CheckHeadquarters(map.RedHQ, map.BlueHQ, sectorIds, issues);
                }
            }

            if (foundNetworkManager == false && Path.GetFileNameWithoutExtension(scenePath) == "Testcene")
            {
                issues.Add(new ProjectValidationIssue(
                    ProjectValidationSeverity.Error,
                    scenePath + " 缺少 NetworkManager。"));
            }
        }
        finally
        {
            if (openedHere && scene.IsValid())
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }

    static void ScanPlayerPrefab(List<ProjectValidationIssue> issues)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (prefab == null)
        {
            issues.Add(new ProjectValidationIssue(
                ProjectValidationSeverity.Error,
                "缺少玩家预制体：" + PlayerPrefabPath));
            return;
        }

        ScanMissingScripts(prefab, PlayerPrefabPath, issues);
        NetworkObject networkObject = prefab.GetComponent<NetworkObject>();
        uint hash = 0;
        if (networkObject != null)
        {
            SerializedObject serialized = new SerializedObject(networkObject);
            SerializedProperty hashProperty = serialized.FindProperty("GlobalObjectIdHash");
            if (hashProperty != null)
            {
                hash = hashProperty.uintValue;
            }
        }

        ProjectValidationRules.CheckNetworkObject(
            PlayerPrefabPath,
            networkObject != null,
            hash,
            issues);

        if (prefab.GetComponent<PlayerHealth>() == null)
        {
            issues.Add(new ProjectValidationIssue(
                ProjectValidationSeverity.Error,
                "玩家预制体缺少 PlayerHealth。"));
        }
    }

    static void ScanMissingScripts(GameObject root, string path, List<ProjectValidationIssue> issues)
    {
        Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
        int missing = 0;
        for (int i = 0; i < transforms.Length; i++)
        {
            missing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transforms[i].gameObject);
        }

        ProjectValidationRules.CheckMissingScript(path + "/" + root.name, missing, issues);
    }

    static void ScanLongComponents(List<ProjectValidationIssue> issues)
    {
        string[] guids = AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets/Scripts" });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".cs"))
            {
                continue;
            }

            int lines = File.ReadAllLines(path).Length;
            ProjectValidationRules.CheckLongComponent(Path.GetFileNameWithoutExtension(path), lines, issues);
        }
    }

    static void ScanAssemblyCycles(List<ProjectValidationIssue> issues)
    {
        issues.Add(new ProjectValidationIssue(
            ProjectValidationSeverity.Warning,
            "程序集尚未拆分：Config 与 World、Infrastructure 与 World、Core 与 Config、Match 与 Networking、Player 与 UI 仍互相引用。"));
    }

    static void ReportMissingAsset<T>(string path, List<ProjectValidationIssue> issues) where T : Object
    {
        if (AssetDatabase.LoadAssetAtPath<T>(path) != null)
        {
            return;
        }

        issues.Add(new ProjectValidationIssue(
            ProjectValidationSeverity.Error,
            "缺少配置：" + path));
    }
}
#endif
