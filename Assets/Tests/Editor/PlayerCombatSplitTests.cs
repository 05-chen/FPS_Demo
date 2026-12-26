using Config;
using Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class PlayerCombatSplitTests
{
    [Test]
    public void WeaponStatsPreferExplicitConfigOverCatalog()
    {
        WeaponConfig catalog = ScriptableObject.CreateInstance<WeaponConfig>();
        WeaponConfig explicitOverride = ScriptableObject.CreateInstance<WeaponConfig>();
        SetWeaponStats(catalog, 0.2f, 100f, 20);
        SetWeaponStats(explicitOverride, 0.35f, 80f, 25);

        WeaponStats stats = WeaponStatResolver.Resolve(
            explicitOverride,
            catalog,
            false,
            new WeaponStats(0.2f, 100f, 20),
            "PlayerCombatSplitTests");

        Assert.AreEqual(0.35f, stats.FireRate);
        Assert.AreEqual(80f, stats.FireRange);
        Assert.AreEqual(25, stats.HitscanDamage);

        Object.DestroyImmediate(catalog);
        Object.DestroyImmediate(explicitOverride);
    }

    [Test]
    public void WeaponStatsKeepExplicitLocalDefaults()
    {
        WeaponConfig catalog = ScriptableObject.CreateInstance<WeaponConfig>();
        SetWeaponStats(catalog, 0.5f, 40f, 9);

        WeaponStats stats = WeaponStatResolver.Resolve(
            null,
            catalog,
            true,
            new WeaponStats(0.2f, 100f, 20),
            "PlayerCombatSplitTests");

        Assert.AreEqual(0.2f, stats.FireRate);
        Assert.AreEqual(100f, stats.FireRange);
        Assert.AreEqual(20, stats.HitscanDamage);

        Object.DestroyImmediate(catalog);
    }

    [Test]
    public void WeaponStatsUseCatalogWhenLocalOverrideDisabled()
    {
        WeaponConfig catalog = ScriptableObject.CreateInstance<WeaponConfig>();
        SetWeaponStats(catalog, 0.4f, 70f, 18);

        WeaponStats stats = WeaponStatResolver.Resolve(
            null,
            catalog,
            false,
            new WeaponStats(0.2f, 100f, 20),
            "PlayerCombatSplitTests");

        Assert.AreEqual(0.4f, stats.FireRate);
        Assert.AreEqual(70f, stats.FireRange);
        Assert.AreEqual(18, stats.HitscanDamage);

        Object.DestroyImmediate(catalog);
    }

    [Test]
    public void WeaponStatsLogMissingConfigAndCaller()
    {
        LogAssert.Expect(
            LogType.Error,
            "[Game][Config] 缺少配置 Resources/Configs/WeaponConfig，调用方=PlayerCombatSplitTests。");

        WeaponStats stats = WeaponStatResolver.Resolve(
            null,
            null,
            false,
            new WeaponStats(0.15f, 55f, 11),
            "PlayerCombatSplitTests");

        Assert.AreEqual(0.15f, stats.FireRate);
        Assert.AreEqual(55f, stats.FireRange);
        Assert.AreEqual(11, stats.HitscanDamage);
    }

    [Test]
    public void HeadshotKillsAlivePlayer()
    {
        PlayerDamageOutcome outcome = PlayerDamageRules.Resolve(
            PlayerLifeState.Alive,
            100,
            20,
            DetailedBodyPart.Head);

        Assert.AreEqual(PlayerLifeState.Dead, outcome.NextLifeState);
        Assert.AreEqual(0, outcome.NextHealth);
        Assert.IsTrue(outcome.InstantKill);
    }

    [Test]
    public void TorsoHitDownsAlivePlayer()
    {
        PlayerDamageOutcome outcome = PlayerDamageRules.Resolve(
            PlayerLifeState.Alive,
            100,
            20,
            DetailedBodyPart.Torso);

        Assert.AreEqual(PlayerLifeState.Downed, outcome.NextLifeState);
        Assert.AreEqual(0, outcome.NextHealth);
    }

    [Test]
    public void LimbHitOnlyReducesHealth()
    {
        PlayerDamageOutcome outcome = PlayerDamageRules.Resolve(
            PlayerLifeState.Alive,
            100,
            20,
            DetailedBodyPart.Arms);

        Assert.AreEqual(PlayerLifeState.Alive, outcome.NextLifeState);
        Assert.AreEqual(80, outcome.NextHealth);
        Assert.AreEqual(InjuryState.Light_Arms, outcome.Injury);
    }

    [Test]
    public void DownedAndDeadIgnoreFurtherHits()
    {
        PlayerDamageOutcome downed = PlayerDamageRules.Resolve(
            PlayerLifeState.Downed,
            0,
            20,
            DetailedBodyPart.Head);
        PlayerDamageOutcome dead = PlayerDamageRules.Resolve(
            PlayerLifeState.Dead,
            0,
            20,
            DetailedBodyPart.Torso);

        Assert.IsFalse(downed.Applied);
        Assert.IsFalse(dead.Applied);
        Assert.AreEqual(PlayerLifeState.Downed, downed.NextLifeState);
        Assert.AreEqual(PlayerLifeState.Dead, dead.NextLifeState);
    }

    [Test]
    public void RemoteSpawnedPlayerCannotReadInputOrOwnCamera()
    {
        Assert.IsFalse(PlayerControlRules.CanReadLocalInput(true, false, true, false, false, false));
        Assert.IsFalse(PlayerControlRules.CanEnableLocalView(true, false, true));
        Assert.IsTrue(PlayerControlRules.CanReadLocalInput(true, true, false, false, false, false));
        Assert.IsTrue(PlayerControlRules.CanEnableLocalView(true, true, true));
    }

    [Test]
    public void OfflineControlFollowsSetControlledFlag()
    {
        Assert.IsTrue(PlayerControlRules.CanReadLocalInput(false, false, true, false, false, false));
        Assert.IsFalse(PlayerControlRules.CanReadLocalInput(false, false, false, false, false, false));
        Assert.IsTrue(PlayerControlRules.CanEnableLocalView(false, false, true));
    }

    static void SetWeaponStats(WeaponConfig config, float fireRate, float fireRange, int damage)
    {
        var serialized = new UnityEditor.SerializedObject(config);
        serialized.FindProperty("fireRate").floatValue = fireRate;
        serialized.FindProperty("fireRange").floatValue = fireRange;
        serialized.FindProperty("hitscanDamage").intValue = damage;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
