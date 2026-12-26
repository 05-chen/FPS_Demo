using System.Collections.Generic;
using UnityEngine;

namespace Infrastructure
{
    public interface IGameEventListener<T>
    {
        void OnEventRaised(T value);
    }

    /// <summary>类型化事件通道。派发时倒序遍历，避免监听器在回调里注销导致漏通知。</summary>
    public abstract class GameEvent<T> : ScriptableObject
    {
        readonly List<IGameEventListener<T>> _listeners = new List<IGameEventListener<T>>();

        public int ListenerCount => _listeners.Count;

        public void Register(IGameEventListener<T> listener)
        {
            if (listener == null || _listeners.Contains(listener))
            {
                return;
            }

            _listeners.Add(listener);
        }

        public void Unregister(IGameEventListener<T> listener)
        {
            if (listener == null)
            {
                return;
            }

            _listeners.Remove(listener);
        }

        /// <summary>通知当前已登记监听器。热路径不分配临时数组。</summary>
        public void Raise(T value)
        {
            for (int i = _listeners.Count - 1; i >= 0; i--)
            {
                _listeners[i].OnEventRaised(value);
            }
        }

        public void ClearListeners()
        {
            _listeners.Clear();
        }

        void OnDisable()
        {
            _listeners.Clear();
        }
    }
}
