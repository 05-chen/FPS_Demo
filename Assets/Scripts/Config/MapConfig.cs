using System;
using Core;
using UnityEngine;
using World;

namespace Config
{
    [Serializable]
    public sealed class SectorDefinition
    {
        [SerializeField] string _id;
        [SerializeField] TeamId _owner;
        [SerializeField, Min(1)] float _duration = 15f;
        [SerializeField, Min(1)] int _weight = 1;
        public string Id => _id;
        public TeamId Owner => _owner;
        public float Duration => Mathf.Max(1f, _duration);
        public int Weight => Mathf.Max(1, _weight);
    }

    /// <summary>按红方总部到蓝方总部排序，相邻的两项互为邻区。</summary>
    [CreateAssetMenu(menuName = "FPS/Config/Linear Map")]
    public sealed class MapConfig : ScriptableObject
    {
        [SerializeField] SectorRuntimeSet _sectors;
        [SerializeField, Tooltip("首项红方总部，末项蓝方总部，中间按战线顺序排列。")]
        SectorDefinition[] _line = Array.Empty<SectorDefinition>();
        public SectorRuntimeSet Sectors => _sectors;
        public int Count => _line.Length;
        public string RedHQ => IdAt(0);
        public string BlueHQ => IdAt(Count - 1);

        /// <summary>越过地图边界时没有邻区。</summary>
        public string IdAt(int index) => index >= 0 && index < Count ? _line[index]?.Id : null;

        /// <summary>左邻更靠近红方总部；越界返回 null。</summary>
        public string LeftId(string id) =>
            TryResolve(id, out _, out int index) ? IdAt(index - 1) : null;

        /// <summary>右邻更靠近蓝方总部；越界返回 null。</summary>
        public string RightId(string id) =>
            TryResolve(id, out _, out int index) ? IdAt(index + 1) : null;

        /// <summary>生成时解析一次，配置无效或 ID 不存在时拒绝登记。</summary>
        public bool TryResolve(string id, out SectorDefinition definition, out int index)
        {
            definition = null;
            index = -1;
            if (_sectors == null || Count < 2) return false;
            for (int i = 0; i < Count; i++)
            {
                string key = IdAt(i);
                if (string.IsNullOrWhiteSpace(key)) return false;
                for (int j = 0; j < i; j++) if (IdAt(j) == key) return false;
                if (key == id) index = i;
            }
            if (index < 0) return false;
            definition = _line[index];
            return true;
        }
    }
}
