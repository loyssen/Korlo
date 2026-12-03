using System;
namespace Korlo.Core
{

    /// <summary>轻量事件通用接口（无参注册形态）。</summary>
    public interface IEasyEvent
    {
        IUnRegister Register(Action onEvent);
    }

    /// <summary>无参轻量事件。基于多播委托，空订阅安全（初始为空调用）。</summary>
    public sealed class EasyEvent : IEasyEvent
    {
        private Action? _onEvent;

        public IUnRegister Register(Action onEvent)
        {
            _onEvent += onEvent;
            return new CustomUnRegister(() => UnRegister(onEvent));
        }

        /// <summary>注册并立即回调一次。</summary>
        public IUnRegister RegisterWithACall(Action onEvent)
        {
            onEvent.Invoke();
            return Register(onEvent);
        }

        public void UnRegister(Action onEvent) => _onEvent -= onEvent;

        public void Trigger() => _onEvent?.Invoke();

        IUnRegister IEasyEvent.Register(Action onEvent) => Register(onEvent);
    }

    public sealed class EasyEvent<T> : IEasyEvent
    {
        private Action<T>? _onEvent;

        public IUnRegister Register(Action<T> onEvent)
        {
            _onEvent += onEvent;
            return new CustomUnRegister(() => UnRegister(onEvent));
        }

        public void UnRegister(Action<T> onEvent) => _onEvent -= onEvent;

        public void Trigger(T t) => _onEvent?.Invoke(t);

        IUnRegister IEasyEvent.Register(Action onEvent) => Register(t => onEvent());
    }

    public sealed class EasyEvent<T, K> : IEasyEvent
    {
        private Action<T, K>? _onEvent;

        public IUnRegister Register(Action<T, K> onEvent)
        {
            _onEvent += onEvent;
            return new CustomUnRegister(() => UnRegister(onEvent));
        }

        public void UnRegister(Action<T, K> onEvent) => _onEvent -= onEvent;

        public void Trigger(T t, K k) => _onEvent?.Invoke(t, k);

        IUnRegister IEasyEvent.Register(Action onEvent) => Register((_, _) => onEvent());
    }

    public sealed class EasyEvent<T, K, S> : IEasyEvent
    {
        private Action<T, K, S>? _onEvent;

        public IUnRegister Register(Action<T, K, S> onEvent)
        {
            _onEvent += onEvent;
            return new CustomUnRegister(() => UnRegister(onEvent));
        }

        public void UnRegister(Action<T, K, S> onEvent) => _onEvent -= onEvent;

        public void Trigger(T t, K k, S s) => _onEvent?.Invoke(t, k, s);

        IUnRegister IEasyEvent.Register(Action onEvent) => Register((_, _, _) => onEvent());
    }
}
