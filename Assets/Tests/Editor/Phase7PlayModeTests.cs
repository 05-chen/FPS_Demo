using System.Collections;
using Match;
using NUnit.Framework;
using UI;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using World;

/// <summary>
/// 进入 PlayMode 后执行的回归。不启动真实 Host/Client。
/// 双机前置条件：两台机器使用同一构建；Steam 已登录；主机开房后客户端加入。
/// 开房、选阵营、加载、战斗、断线、重连、结算、下一局和退出需人工双机执行。
/// </summary>
public class Phase7PlayModeTests
{
    const string GameplayScenePath = "Assets/Scenes/Testcene_GamePlay.unity";

    [UnityTest]
    public IEnumerator PlayerPrefabInstantiatesWithNetworkObject()
    {
        OpenGameplaySceneIfNeeded();
        yield return new EnterPlayMode();

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Player/Player.prefab");
        Assert.IsNotNull(prefab, "找不到 Assets/Player/Player.prefab");

        GameObject instance = Object.Instantiate(prefab);
        yield return null;

        Assert.IsNotNull(instance.GetComponent<NetworkObject>());
        Assert.IsNotNull(instance.GetComponent<PlayerHealth>());
        Object.Destroy(instance);

        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator GameplayUiBinderCanDisableAndEnableTwice()
    {
        OpenGameplaySceneIfNeeded();
        yield return new EnterPlayMode();

        GameObject host = new GameObject("UT_GameplayUiBinder");
        host.AddComponent<GameplayUiBinder>();
        yield return null;

        host.SetActive(false);
        yield return null;
        host.SetActive(true);
        yield return null;
        host.SetActive(false);
        yield return null;
        host.SetActive(true);
        yield return null;

        Object.Destroy(host);
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator LobbySceneCanReload()
    {
        OpenGameplaySceneIfNeeded();
        yield return new EnterPlayMode();

        yield return SceneManager.LoadSceneAsync("Testcene");
        yield return null;
        Assert.AreEqual("Testcene", SceneManager.GetActiveScene().name);

        yield return SceneManager.LoadSceneAsync("Testcene");
        yield return null;
        Assert.AreEqual("Testcene", SceneManager.GetActiveScene().name);

        yield return new ExitPlayMode();
    }

    [Test]
    public void DeathDuringSettlementStaysBlockedWithoutNetworkSession()
    {
        Assert.IsFalse(RespawnRules.CanRespawn(MatchRoundPhase.MatchEnded, 4, 4, true, true, false));
        Assert.IsFalse(MatchRules.CanShowResult(MatchRoundPhase.MatchEnded, 4, 4, 4));
        Assert.IsFalse(MatchUiRestoreRules.CanRestoreMatchEnd(true, true, false, true, 3, 4, true));
    }

    static void OpenGameplaySceneIfNeeded()
    {
        if (Application.isPlaying)
        {
            return;
        }

        Scene active = SceneManager.GetActiveScene();
        if (active.path == GameplayScenePath)
        {
            return;
        }

        EditorSceneManager.OpenScene(GameplayScenePath);
    }
}
