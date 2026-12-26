using System;
using System.Collections.Generic;
using UnityEngine;

namespace Infrastructure
{
    /// <summary>运行时实例集合。场景引用不序列化，退出运行或禁用资源时清空。</summary>
    public abstract class RuntimeSet<T> : ScriptableObject where T : class
    {
        [NonSerialized] readonly List<T> _items = new List<T>();

        public event Action Changed;

        public int Count => _items.Count;

        public T this[int index] => _items[index];

        /// <summary>登记实例。空引用或同一实例重复登记时返回 false。</summary>
        public virtual bool Register(T item)
        {
            if (item == null || _items.Contains(item))
            {
                return false;
            }

            _items.Add(item);
            RaiseChanged();
            return true;
        }

        /// <summary>对称注销。未登记的实例直接忽略。</summary>
        public virtual void Unregister(T item)
        {
            if (item == null || !_items.Remove(item))
            {
                return;
            }

            RaiseChanged();
        }

        public bool Contains(T item) => item != null && _items.Contains(item);

        /// <summary>丢掉全部运行时引用，不改资源本身。</summary>
        public virtual void Clear()
        {
            if (_items.Count == 0)
            {
                return;
            }

            _items.Clear();
            RaiseChanged();
        }

        /// <summary>复制当前实例，避免调用方拿到内部列表。</summary>
        public void CopyTo(List<T> destination)
        {
            if (destination == null)
            {
                return;
            }

            destination.Clear();
            for (int i = 0; i < _items.Count; i++)
            {
                destination.Add(_items[i]);
            }
        }

        protected void RaiseChanged() => Changed?.Invoke();

        protected virtual void OnDisable()
        {
            _items.Clear();
            Changed = null;
        }
    }
}
