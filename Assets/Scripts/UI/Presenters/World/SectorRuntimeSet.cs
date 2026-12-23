using System;
using System.Collections.Generic;
using UnityEngine;

namespace World
{
    /// <summary>只保存当前地图已生成的战区；实例索引不会写入资源。</summary>
    [CreateAssetMenu(menuName = "FPS/Runtime Sets/Sectors")]
    public sealed class SectorRuntimeSet : ScriptableObject
    {
        [NonSerialized] readonly Dictionary<string, SectorManager> _items = new Dictionary<string, SectorManager>();
        public event Action Changed;
        public event Action OwnershipChanged;
        public int Count => _items.Count;

        /// <summary>按 ID 读取，地图边缘的空邻区返回 null。</summary>
        public SectorManager Find(string id) => id != null && _items.TryGetValue(id, out var item) ? item : null;

        /// <summary>网络生成时登记。重复 ID 拒绝写入，避免后生成的实例覆盖先登记的战区。</summary>
        public bool Register(SectorManager item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.SectorId))
            {
                GameLog.Error("Sector", "登记战区失败：实例或 SectorId 为空。");
                return false;
            }

            var existing = Find(item.SectorId);
            if (existing != null && existing != item)
            {
                GameLog.Error("Sector", "重复的战区 ID：" + item.SectorId);
                return false;
            }

            _items[item.SectorId] = item;
            NotifyOwnership();
            return true;
        }

        /// <summary>销毁或取消生成时注销，避免 HUD 继续读到旧实例。</summary>
        public void Unregister(SectorManager item)
        {
            if (item == null || !ReferenceEquals(Find(item.SectorId), item))
            {
                return;
            }

            _items.Remove(item.SectorId);
            NotifyOwnership();
        }

        /// <summary>换局或场景卸载时丢掉全部运行时引用，不改资源本身。</summary>
        public void Clear()
        {
            if (_items.Count == 0)
            {
                return;
            }

            _items.Clear();
            NotifyOwnership();
        }

        /// <summary>复制当前已登记战区，供重置和限时统计使用，避免每帧全场查找。</summary>
        public void CopyTo(List<SectorManager> destination)
        {
            if (destination == null)
            {
                return;
            }

            destination.Clear();
            foreach (SectorManager item in _items.Values)
            {
                destination.Add(item);
            }
        }

        public void NotifyHud() => Changed?.Invoke();

        public void NotifyOwnership()
        {
            Changed?.Invoke();
            OwnershipChanged?.Invoke();
        }

        void OnDisable()
        {
            _items.Clear();
            Changed = null;
            OwnershipChanged = null;
        }
    }
}
