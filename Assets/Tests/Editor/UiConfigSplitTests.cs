using Config;
using Match;
using NUnit.Framework;
using UnityEngine;
using World;

public class UiConfigSplitTests
{
    [Test]
    public void MatchConfigOwnsPostMatchAndSpawnWaitDurations()
    {
        MatchConfig config = ScriptableObject.CreateInstance<MatchConfig>();
        Assert.AreEqual(5f, config.PostMatchWaitSeconds);
        Assert.AreEqual(5f, config.SpawnManagerReadyWaitSeconds);
        Object.DestroyImmediate(config);
    }

    [Test]
    public void ConfigSetWinsOverResourcesFallback()
    {
        MatchConfig fromSet = ScriptableObject.CreateInstance<MatchConfig>();
        MatchConfig fromResources = ScriptableObject.CreateInstance<MatchConfig>();

        MatchConfig resolved = GameConfigCatalog.ResolvePreferred(
            fromSet,
            fromResources,
            "Configs/MatchConfig",
            "UiConfigSplitTests");

        Assert.AreSame(fromSet, resolved);
        Object.DestroyImmediate(fromSet);
        Object.DestroyImmediate(fromResources);
    }

    [Test]
    public void LateUiRestoreUsesMatchSnapshotInsteadOfObjectNames()
    {
        Assert.IsTrue(MatchUiRestoreRules.CanRestoreMatchEnd(
            matchEnded: true,
            postMatchWaiting: true,
            awaitingDismiss: false,
            awaitingPostMatchAdmission: false,
            dismissedRound: 1,
            currentRound: 2,
            hasLocalParticipant: true));
        Assert.IsFalse(MatchUiRestoreRules.CanRestoreMatchEnd(
            true, true, false, true, 1, 2, true));
        Assert.IsFalse(MatchUiRestoreRules.CanRestoreMatchEnd(
            true, true, true, false, 1, 2, true));
    }

    [Test]
    public void SceneLobbyBindingsResolveAssignedPlayersWithoutSearchingNames()
    {
        GameObject host = new GameObject("UT_LobbyBindings");
        GameObject red = new GameObject("NotNamedRed");
        GameObject blue = new GameObject("NotNamedBlue");
        SceneLobbyBindings bindings = host.AddComponent<SceneLobbyBindings>();
        bindings.Assign(red, blue);

        Assert.AreSame(red, bindings.RedOfflinePlayer);
        Assert.AreSame(blue, bindings.BlueOfflinePlayer);
        Assert.IsTrue(bindings.HasOfflinePlayers);

        Object.DestroyImmediate(red);
        Object.DestroyImmediate(blue);
        Object.DestroyImmediate(host);
    }

    [Test]
    public void ConfigSourceLabelDistinguishesOverrideCatalogAndFallback()
    {
        Assert.AreEqual("Inspector", ConfigSourceRules.Describe(true, true, true));
        Assert.AreEqual("ScriptableObjects", ConfigSourceRules.Describe(false, true, true));
        Assert.AreEqual("Resources", ConfigSourceRules.Describe(false, false, true));
        Assert.AreEqual("Missing", ConfigSourceRules.Describe(false, false, false));
    }
}
