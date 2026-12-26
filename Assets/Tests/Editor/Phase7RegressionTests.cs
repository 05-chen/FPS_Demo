using Core;
using Match;
using NUnit.Framework;
using World;

public class Phase7RegressionTests
{
    [Test]
    public void FactionPromptSendsOnceUntilReset()
    {
        Assert.IsTrue(FactionPromptRules.ShouldPrompt(PlayerSessionStatus.InLobby, false, false));
        Assert.IsFalse(FactionPromptRules.ShouldPrompt(PlayerSessionStatus.InLobby, false, true));
        Assert.IsFalse(FactionPromptRules.ShouldPrompt(PlayerSessionStatus.None, false, false));
        Assert.IsFalse(FactionPromptRules.ShouldPrompt(PlayerSessionStatus.FactionChosen, true, false));
    }

    [Test]
    public void HostTimeoutFailsLoadWhileRemoteTimeoutDoesNot()
    {
        Assert.AreEqual(
            MatchSceneLoadResult.TimedOut,
            MatchSceneLoader.ResolveResult(new ulong[] { 0 }, new ulong[] { 0 }));
        Assert.AreEqual(
            MatchSceneLoadResult.Failed,
            MatchSceneLoader.ResolveResult(new ulong[] { 2 }, new ulong[0]));
        Assert.AreEqual(
            MatchSceneLoadResult.Completed,
            MatchSceneLoader.ResolveResult(new ulong[] { 0, 2 }, new ulong[] { 2 }));
    }

    [Test]
    public void CancelledLoaderStartsCancelled()
    {
        var loader = new MatchSceneLoader();
        loader.Cancel();
        Assert.AreEqual(MatchSceneLoadResult.Cancelled, loader.Result);
    }

    [Test]
    public void DeathDuringSettlementCannotRespawnOrReopenDismissedResult()
    {
        Assert.IsFalse(RespawnRules.CanRespawn(MatchRoundPhase.MatchEnded, 3, 3, true, true, false));
        Assert.IsFalse(RespawnRules.CanRespawn(MatchRoundPhase.PostMatchWaiting, 3, 3, true, true, false));
        Assert.IsFalse(MatchRules.CanShowResult(MatchRoundPhase.PostMatchWaiting, 3, 3, 3));
        Assert.IsTrue(MatchUiRestoreRules.CanRestoreMatchEnd(true, true, false, false, 2, 3, true));
        Assert.IsFalse(MatchUiRestoreRules.CanRestoreMatchEnd(true, true, true, false, 3, 3, true));
    }

    [Test]
    public void SpawnStillRequiresConnectionAndPlayableTeam()
    {
        Assert.IsFalse(SpawnEligibilityRules.CanSpawn(
            true, true, MatchRoundPhase.Playing, false, true, false, true, true));
        Assert.IsTrue(SpawnEligibilityRules.ShouldReuseExistingPlayer(true));
    }
}
