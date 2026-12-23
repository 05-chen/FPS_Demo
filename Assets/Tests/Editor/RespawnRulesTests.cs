using Match;
using NUnit.Framework;
using World;

public class RespawnRulesTests
{
    [Test]
    public void RespawnRequiresCurrentDeadParticipant()
    {
        Assert.IsTrue(RespawnRules.CanRespawn(MatchRoundPhase.Playing, 7, 7, true, true, false));
        Assert.IsFalse(RespawnRules.CanRespawn(MatchRoundPhase.Playing, 6, 7, true, true, false));
        Assert.IsFalse(RespawnRules.CanRespawn(MatchRoundPhase.Playing, 7, 7, false, true, false));
        Assert.IsFalse(RespawnRules.CanRespawn(MatchRoundPhase.Playing, 7, 7, true, false, false));
    }

    [Test]
    public void NonPlayingPhasesRejectNetworkRespawn()
    {
        foreach (MatchRoundPhase phase in System.Enum.GetValues(typeof(MatchRoundPhase)))
            if (phase != MatchRoundPhase.Playing)
                Assert.IsFalse(RespawnRules.CanRespawn(phase, 1, 1, true, true, false));
    }

    [Test]
    public void OnlyPracticeCanRespawnWithoutRound()
    {
        Assert.IsTrue(RespawnRules.CanRespawn(MatchRoundPhase.None, 0, 0, true, true, true));
        Assert.IsFalse(RespawnRules.CanRespawn(MatchRoundPhase.None, 0, 0, true, true, false));
    }

    [Test]
    public void ResultRequiresUndismissedParticipantDuringSettlement()
    {
        const MatchRoundPhase waiting = MatchRoundPhase.PostMatchWaiting;
        Assert.IsTrue(MatchRules.CanShowResult(waiting, 3, 3, 2));
        Assert.IsTrue(MatchRules.CanShowResult(MatchRoundPhase.MatchEnded, 3, 3, 0));
        Assert.IsFalse(MatchRules.CanShowResult(waiting, 3, 0, 0));
        Assert.IsFalse(MatchRules.CanShowResult(waiting, 3, 3, 3));
        Assert.IsFalse(MatchRules.CanShowResult(MatchRoundPhase.Playing, 3, 3, 0));
    }

    [Test]
    public void RemoteTimeoutDoesNotAbortHost()
    {
        Assert.AreEqual(MatchSceneLoadResult.Completed, MatchSceneLoader.ResolveResult(new ulong[] { 0 }, new ulong[] { 2 }));
        Assert.AreEqual(MatchSceneLoadResult.TimedOut, MatchSceneLoader.ResolveResult(new ulong[] { 2 }, new ulong[] { 0 }));
    }
}
