using Config;
using Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using World;

public class MapAndSectorRuntimeTests
{
    [Test]
    public void MapConfigResolvesLinearHeadquartersAndNeighbors()
    {
        MapConfig map = CreateMap(
            ("Sector_A", TeamId.Red),
            ("Sector_B", TeamId.None),
            ("Sector_C", TeamId.Blue));

        Assert.AreEqual("Sector_A", map.RedHQ);
        Assert.AreEqual("Sector_C", map.BlueHQ);
        Assert.AreEqual("Sector_A", map.LeftId("Sector_B"));
        Assert.AreEqual("Sector_C", map.RightId("Sector_B"));
        Assert.IsNull(map.LeftId("Sector_A"));
        Assert.IsNull(map.RightId("Sector_C"));
        Assert.IsTrue(map.TryResolve("Sector_B", out SectorDefinition definition, out int index));
        Assert.AreEqual(1, index);
        Assert.AreEqual(TeamId.None, definition.Owner);

        Object.DestroyImmediate(map.Sectors);
        Object.DestroyImmediate(map);
    }

    [Test]
    public void RuntimeSetRejectsDuplicateIdAndClearsOnDemand()
    {
        SectorRuntimeSet set = ScriptableObject.CreateInstance<SectorRuntimeSet>();
        SectorManager first = CreateSector("Sector_A");
        SectorManager duplicate = CreateSector("Sector_A");
        SectorManager other = CreateSector("Sector_B");

        Assert.IsTrue(set.Register(first));
        LogAssert.Expect(LogType.Error, "[Game][Sector] 重复的战区 ID：Sector_A");
        Assert.IsFalse(set.Register(duplicate));
        Assert.IsTrue(set.Register(other));
        Assert.AreEqual(2, set.Count);
        Assert.AreSame(first, set.Find("Sector_A"));

        set.Unregister(first);
        Assert.IsNull(set.Find("Sector_A"));
        Assert.AreEqual(1, set.Count);

        set.Clear();
        Assert.AreEqual(0, set.Count);
        Assert.IsNull(set.Find("Sector_B"));

        Object.DestroyImmediate(first.gameObject);
        Object.DestroyImmediate(duplicate.gameObject);
        Object.DestroyImmediate(other.gameObject);
        Object.DestroyImmediate(set);
    }

    static MapConfig CreateMap(params (string id, TeamId owner)[] line)
    {
        SectorRuntimeSet sectors = ScriptableObject.CreateInstance<SectorRuntimeSet>();
        MapConfig map = ScriptableObject.CreateInstance<MapConfig>();
        SerializedObject serialized = new SerializedObject(map);
        serialized.FindProperty("_sectors").objectReferenceValue = sectors;
        SerializedProperty lineProperty = serialized.FindProperty("_line");
        lineProperty.arraySize = line.Length;
        for (int i = 0; i < line.Length; i++)
        {
            SerializedProperty element = lineProperty.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("_id").stringValue = line[i].id;
            element.FindPropertyRelative("_owner").enumValueIndex = (int)line[i].owner;
            element.FindPropertyRelative("_duration").floatValue = 15f;
            element.FindPropertyRelative("_weight").intValue = 1;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        return map;
    }

    static SectorManager CreateSector(string id)
    {
        GameObject go = new GameObject(id);
        SectorManager manager = go.AddComponent<SectorManager>();
        SerializedObject serialized = new SerializedObject(manager);
        serialized.FindProperty("sectorId").stringValue = id;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return manager;
    }
}
