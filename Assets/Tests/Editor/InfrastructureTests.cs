using Config;
using Infrastructure;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class InfrastructureTests
{
    sealed class TestRuntimeSet : RuntimeSet<Transform>
    {
    }

    sealed class TestIntEvent : GameEvent<int>
    {
    }

    sealed class TestIntListener : GameEventListener<int>
    {
    }

    [Test]
    public void RuntimeSetRejectsDuplicateReferenceAndClears()
    {
        TestRuntimeSet set = ScriptableObject.CreateInstance<TestRuntimeSet>();
        Transform first = new GameObject("UT_SetA").transform;
        Transform second = new GameObject("UT_SetB").transform;

        Assert.IsTrue(set.Register(first));
        Assert.IsFalse(set.Register(first));
        Assert.IsTrue(set.Register(second));
        Assert.AreEqual(2, set.Count);
        Assert.IsTrue(set.Contains(first));

        set.Unregister(first);
        Assert.IsFalse(set.Contains(first));
        Assert.AreEqual(1, set.Count);

        set.Clear();
        Assert.AreEqual(0, set.Count);
        Assert.IsFalse(set.Contains(second));

        Object.DestroyImmediate(first.gameObject);
        Object.DestroyImmediate(second.gameObject);
        Object.DestroyImmediate(set);
    }

    [Test]
    public void GameEventListenerRespondsOnceAfterDisableAndEnable()
    {
        TestIntEvent channel = ScriptableObject.CreateInstance<TestIntEvent>();
        GameObject host = new GameObject("UT_Listener");
        TestIntListener listener = host.AddComponent<TestIntListener>();
        int calls = 0;
        int last = 0;
        listener.Bind(channel, value =>
        {
            calls++;
            last = value;
        });

        channel.Raise(3);
        Assert.AreEqual(1, calls);
        Assert.AreEqual(3, last);

        host.SetActive(false);
        channel.Raise(4);
        Assert.AreEqual(1, calls);

        host.SetActive(true);
        channel.Raise(5);
        Assert.AreEqual(2, calls);
        Assert.AreEqual(5, last);

        Object.DestroyImmediate(host);
        Object.DestroyImmediate(channel);
    }

    [Test]
    public void ConfigResolvePrefersExplicitOverride()
    {
        MatchConfig catalog = ScriptableObject.CreateInstance<MatchConfig>();
        MatchConfig explicitOverride = ScriptableObject.CreateInstance<MatchConfig>();

        MatchConfig resolved = GameConfigCatalog.Resolve(
            explicitOverride,
            catalog,
            "Configs/MatchConfig",
            "InfrastructureTests");

        Assert.AreSame(explicitOverride, resolved);

        Object.DestroyImmediate(catalog);
        Object.DestroyImmediate(explicitOverride);
    }

    [Test]
    public void ConfigResolveLogsMissingResourceAndCaller()
    {
        LogAssert.Expect(
            LogType.Error,
            "[Game][Config] 缺少配置 Resources/Configs/MissingConfig，调用方=InfrastructureTests。");

        MatchConfig resolved = GameConfigCatalog.Resolve<MatchConfig>(
            null,
            null,
            "Configs/MissingConfig",
            "InfrastructureTests");

        Assert.IsNull(resolved);
    }
}
