using System;
using System.Collections.Generic;
using Infrastructure;
using UnityEngine;

namespace World
{
    /// <summary>只保存当前地图已生成的战区；实例索引不会写入资源。</summary>
    [CreateAssetMenu(menuName = "FPS/Runtime Sets/Sectors")]
    public sealed class SectorRuntimeSet : RuntimeSet<SectorManager>
    {
        [NonSerialized] readonly Dictionary<string, SectorManager> _byId =
            new Dictionary<string, SectorManager>();

        public event Action OwnershipChanged;

        /// <summary>按 ID 读取，地图边缘的空邻区返回 null。</summary>
        public SectorManager Find(string id) =>
            id != null && _byId.TryGetValue(id, out SectorManager item) ? item : null;

        /// <summary>网络生成时登记。重复 ID 拒绝写入，避免后生成的实例覆盖先登记的战区。</summary>
        public override bool Register(SectorManager item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.SectorId))
            {
                GameLog.Error("Sector", "登记战区失败：实例或 SectorId 为空。");
                return false;
            }

            SectorManager existing = Find(item.SectorId);
            if (existing != null && existing != item)
            {
                GameLog.Error("Sector", "重复的战区 ID：" + item.SectorId);
                return false;
            }

            if (existing == item)
            {
                return true;
            }

            _byId[item.SectorId] = item;
            base.Register(item);
            NotifyOwnership();
            return true;
        }

        /// <summary>销毁或取消生成时注销，避免 HUD 继续读到旧实例。</summary>
        public override void Unregister(SectorManager item)
        {
            if (item == null || !ReferenceEquals(Find(item.SectorId), item))
            {
                return;
            }

            _byId.Remove(item.SectorId);
            base.Unregister(item);
            NotifyOwnership();
        }

        /// <summary>换局或场景卸载时丢掉全部运行时引用，不改资源本身。</summary>
        public override void Clear()
        {
            if (_byId.Count == 0 && Count == 0)
            {
                return;
            }

            _byId.Clear();
            base.Clear();
            NotifyOwnership();
        }

        public void NotifyHud() => RaiseChanged();

        public void NotifyOwnership()
        {
            RaiseChanged();
            OwnershipChanged?.Invoke();
        }

        protected override void OnDisable()
        {
            _byId.Clear();
            OwnershipChanged = null;
            base.OnDisable();
        }
    }
}
