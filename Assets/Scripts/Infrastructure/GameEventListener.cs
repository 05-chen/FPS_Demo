using System;
using UnityEngine;

namespace Infrastructure
{
    /// <summary>启用时订阅、禁用时退订。重复启用不会叠两次回调。编辑模式也走启用和禁用，禁用后不再收到通知。</summary>
    [ExecuteAlways]
    public class GameEventListener<T> : MonoBehaviour, IGameEventListener<T>
    {
        GameEvent<T> _channel;
        Action<T> _handler;
        bool _subscribed;

        public void Bind(GameEvent<T> channel, Action<T> handler)
        {
            Unsubscribe();
            _channel = channel;
            _handler = handler;
            if (isActiveAndEnabled)
            {
                Subscribe();
            }
        }

        public void OnEventRaised(T value)
        {
            _handler?.Invoke(value);
        }

        void OnEnable()
        {
            Subscribe();
        }

        void OnDisable()
        {
            Unsubscribe();
        }

        void Subscribe()
        {
            if (_subscribed || _channel == null)
            {
                return;
            }

            _channel.Register(this);
            _subscribed = true;
        }

        void Unsubscribe()
        {
            if (!_subscribed || _channel == null)
            {
                _subscribed = false;
                return;
            }

            _channel.Unregister(this);
            _subscribed = false;
        }
    }
}
