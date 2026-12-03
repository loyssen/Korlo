using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>
    /// 类型事件总线。以事件类型为键的注册/发送/注销；
    /// 架构中枢持有一个实例（经 Architecture 的 SendEvent/RegisterEvent 访问）。
    /// </summary>
    public class TypeEventSystem
    {
        private readonly Dictionary<Type, IEasyEvent> _events = new();

        public void Send<TEvent>() where TEvent : new() =>
            (_events.GetValueOrDefault(typeof(TEvent)) as EasyEvent<TEvent>)?.Trigger(new TEvent());

        public void Send<TEvent>(TEvent e) =>
            (_events.GetValueOrDefault(typeof(TEvent)) as EasyEvent<TEvent>)?.Trigger(e);

        public IUnRegister Register<TEvent>(Action<TEvent> onEvent)
        {
            var type = typeof(TEvent);
            if (_events.TryGetValue(type, out var existing) && existing is EasyEvent<TEvent> typed)
                return typed.Register(onEvent);

            var newEvent = new EasyEvent<TEvent>();
            _events[type] = newEvent;
            return newEvent.Register(onEvent);
        }

        public void UnRegister<TEvent>(Action<TEvent> onEvent)
        {
            if (_events.GetValueOrDefault(typeof(TEvent)) is EasyEvent<TEvent> typed)
                typed.UnRegister(onEvent);
        }
    }
}
