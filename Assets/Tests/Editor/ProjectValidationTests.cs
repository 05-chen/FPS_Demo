using System.Collections.Generic;
using NUnit.Framework;

public class ProjectValidationTests
{
    [Test]
    public void DuplicateSectorIdsAreErrors()
    {
        var issues = new List<ProjectValidationIssue>();
        ProjectValidationRules.CheckDuplicateIds(
            new[] { "Sector_A", "Sector_B", "Sector_A" },
            issues);

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(ProjectValidationSeverity.Error, issues[0].Severity);
        StringAssert.Contains("Sector_A", issues[0].Message);
    }

    [Test]
    public void MissingHeadquartersAreErrors()
    {
        var issues = new List<ProjectValidationIssue>();
        ProjectValidationRules.CheckHeadquarters(
            "Sector_A",
            "Sector_E",
            new[] { "Sector_A", "Sector_B" },
            issues);

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(ProjectValidationSeverity.Error, issues[0].Severity);
        StringAssert.Contains("Sector_E", issues[0].Message);
    }

    [Test]
    public void EmptySpawnZonesAreErrors()
    {
        var issues = new List<ProjectValidationIssue>();
        ProjectValidationRules.CheckSpawnZones(0, 2, issues);
        ProjectValidationRules.CheckSpawnZones(1, 0, issues);

        Assert.AreEqual(2, issues.Count);
        Assert.IsTrue(ProjectValidationRules.HasErrors(issues));
    }

    [Test]
    public void MissingBuildScenesAreErrors()
    {
        var issues = new List<ProjectValidationIssue>();
        ProjectValidationRules.CheckRequiredScenes(
            new[] { "Testcene" },
            "Testcene",
            "Testcene_GamePlay",
            issues);

        Assert.AreEqual(1, issues.Count);
        StringAssert.Contains("Testcene_GamePlay", issues[0].Message);
    }

    [Test]
    public void MissingNetworkObjectAndZeroHashAreErrors()
    {
        var issues = new List<ProjectValidationIssue>();
        ProjectValidationRules.CheckNetworkObject("Assets/Player/Player.prefab", false, 0, issues);
        ProjectValidationRules.CheckNetworkObject("Assets/Player/Player.prefab", true, 0, issues);

        Assert.AreEqual(2, issues.Count);
        Assert.IsTrue(ProjectValidationRules.HasErrors(issues));
    }

    [Test]
    public void LongComponentsOnlyWarn()
    {
        var issues = new List<ProjectValidationIssue>();
        ProjectValidationRules.CheckLongComponent("SectorManager", 685, issues);
        ProjectValidationRules.CheckLongComponent("MatchClockRules", 40, issues);

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(ProjectValidationSeverity.Warning, issues[0].Severity);
        Assert.IsFalse(ProjectValidationRules.HasErrors(issues));
    }
}
