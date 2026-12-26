using Match;
using NUnit.Framework;
using World;

public class MatchSessionSplitTests
{
    [Test]
    public void RemainingSecondsStayZeroWhenMatchEndedOrUnspawned()
    {
        Assert.AreEqual(0f, MatchClockRules.RemainingSeconds(false, false, MatchRoundPhase.Playing, 12f, 20d, 8d));
        Assert.AreEqual(0f, MatchClockRules.RemainingSeconds(true, true, MatchRoundPhase.Playing, 12f, 20d, 8d));
    }

    [Test]
    public void RemainingSecondsUseTimerBeforeClockStarts()
    {
        Assert.AreEqual(15f, MatchClockRules.RemainingSeconds(true, false, MatchRoundPhase.FactionSelection, 15f, 0d, 3d));
        Assert.AreEqual(15f, MatchClockRules.RemainingSeconds(true, false, MatchRoundPhase.Playing, 15f, 0d, 3d));
    }

    [Test]
    public void RemainingSecondsFollowServerDeadlineWhilePlaying()
    {
        Assert.AreEqual(7f, MatchClockRules.RemainingSeconds(true, false, MatchRoundPhase.Playing, 15f, 20d, 13d));
        Assert.AreEqual(0f, MatchClockRules.RemainingSeconds(true, false, MatchRoundPhase.Playing, 15f, 20d, 25d));
    }

    [Test]
    public void ClockStartsOnlyAfterPlayingAndStopsAtZeroDeadline()
    {
        Assert.AreEqual(23d, MatchClockRules.StartDeadline(8d, 15f));
        Assert.AreEqual(0d, MatchClockRules.StoppedDeadline);
        Assert.IsTrue(MatchClockRules.ShouldRun(MatchRoundPhase.Playing, false));
        Assert.IsFalse(MatchClockRules.ShouldRun(MatchRoundPhase.FactionSelection, false));
        Assert.IsFalse(MatchClockRules.ShouldRun(MatchRoundPhase.Playing, true));
    }

    [Test]
    public void RoundControlAllowsBeginAndPlayingFromExpectedPhases()
    {
        Assert.IsTrue(MatchRoundControl.CanBeginNewRound(MatchRoundPhase.None));
        Assert.IsTrue(MatchRoundControl.CanBeginNewRound(MatchRoundPhase.PreparingNextRound));
        Assert.IsFalse(MatchRoundControl.CanBeginNewRound(MatchRoundPhase.Playing));
        Assert.IsTrue(MatchRoundControl.CanEnterPlaying(MatchRoundPhase.FactionSelection));
        Assert.IsTrue(MatchRoundControl.CanEnterPlaying(MatchRoundPhase.None));
        Assert.IsFalse(MatchRoundControl.CanEnterPlaying(MatchRoundPhase.PostMatchWaiting));
        Assert.IsTrue(MatchNextRoundPreparer.CanStart(MatchRoundPhase.PostMatchWaiting));
        Assert.IsFalse(MatchNextRoundPreparer.CanStart(MatchRoundPhase.Playing));
    }

    [Test]
    public void SpawnRequiresServerConnectionAndPlayableTeam()
    {
        Assert.IsTrue(SpawnEligibilityRules.CanSpawn(true, true, MatchRoundPhase.FactionSelection, false, true, true, true, true));
        Assert.IsFalse(SpawnEligibilityRules.CanSpawn(false, true, MatchRoundPhase.Playing, false, true, true, true, true));
        Assert.IsFalse(SpawnEligibilityRules.CanSpawn(true, true, MatchRoundPhase.Playing, false, true, false, true, true));
        Assert.IsFalse(SpawnEligibilityRules.CanSpawn(true, true, MatchRoundPhase.PostMatchWaiting, false, true, true, true, true));
        Assert.IsFalse(SpawnEligibilityRules.CanSpawn(true, true, MatchRoundPhase.Playing, true, true, true, true, true));
        Assert.IsFalse(SpawnEligibilityRules.CanSpawn(true, true, MatchRoundPhase.Playing, false, true, true, false, true));
        Assert.IsFalse(SpawnEligibilityRules.CanSpawn(true, true, MatchRoundPhase.Playing, false, true, true, true, false));
    }

    [Test]
    public void ExistingSpawnedPlayerIsReusedInsteadOfCreatingAnother()
    {
        Assert.IsTrue(SpawnEligibilityRules.ShouldReuseExistingPlayer(true));
        Assert.IsFalse(SpawnEligibilityRules.ShouldReuseExistingPlayer(false));
    }

    [Test]
    public void SessionObjectsSurviveSceneChangesWhileRoundAndPlayersDoNot()
    {
        Assert.IsTrue(SessionLifetimeRules.SurvivesSceneChange(SessionObjectKind.SteamSession));
        Assert.IsTrue(SessionLifetimeRules.SurvivesSceneChange(SessionObjectKind.NgoNetwork));
        Assert.IsFalse(SessionLifetimeRules.SurvivesSceneChange(SessionObjectKind.MatchScene));
        Assert.IsFalse(SessionLifetimeRules.SurvivesSceneChange(SessionObjectKind.RoundState));
        Assert.IsFalse(SessionLifetimeRules.SurvivesSceneChange(SessionObjectKind.PlayerObject));
        Assert.IsFalse(SessionLifetimeRules.SurvivesRoundChange(SessionObjectKind.PlayerObject));
        Assert.IsTrue(SessionLifetimeRules.SurvivesRoundChange(SessionObjectKind.SteamSession));
        Assert.IsTrue(SessionLifetimeRules.SurvivesRoundChange(SessionObjectKind.NgoNetwork));
    }

    [Test]
    public void MatchResultKeepsWinnerSweepAndRound()
    {
        MatchResult result = new MatchResult(Core.TeamId.Red, true, 4);
        Assert.AreEqual(Core.TeamId.Red, result.Winner);
        Assert.IsTrue(result.Sweep);
        Assert.AreEqual(4u, result.RoundId);
        Assert.IsTrue(result.HasPlayableWinner);
    }
}
