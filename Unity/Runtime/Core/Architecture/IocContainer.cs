using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>
    /// 类型键容器。以注册类型为键存取单实例；
    /// 重复注册与未注册获取都给出明确诊断（不允许静默覆盖/返回 null）。
    /// </summary>
    public class IocContainer
    {
        private readonly Dictionary<Type, object> _instances = new();

        /// <summary>注册实例。键已存在时抛异常（需要替换请显式 <see cref="Replace"/>）。</summary>
        public void Register<T>(T instance) => Register(typeof(T), instance!);

        public void Register(Type registeredType, object instance)
        {
            if (_instances.ContainsKey(registeredType))
                throw new InvalidOperationException(
                    $"类型 {registeredType.FullName} 已注册（现存实例 {_instances[registeredType].GetType().FullName}）。"
                    + $"重复注册通常意味着装配逻辑错误；如确需替换请使用 Replace。");

            _instances.Add(registeredType, instance);
        }

        /// <summary>替换已注册实例（或直接注册新实例）。热重载/玩法域重灌场景使用。</summary>
        public void Replace<T>(T instance) => Replace(typeof(T), instance!);

        public void Replace(Type registeredType, object instance)
        {
            _instances[registeredType] = instance;
        }

        public T Get<T>(string kindHint = "对象") where T : class
        {
            var key = typeof(T);
            if (!_instances.TryGetValue(key, out var instance))
                throw new InvalidOperationException(
                    $"未注册{kindHint}：{key.FullName}。请先在装配根（或对应 Module）完成注册后再获取。");
            return (T)instance;
        }

        public object GetByType(Type type)
        {
            if (!_instances.TryGetValue(type, out var instance))
                throw new InvalidOperationException($"未注册对象：{type.FullName}。");
            return instance;
        }

        public bool IsRegistered<T>() where T : class => _instances.ContainsKey(typeof(T));

        /// <summary>已注册的全部类型键（条件系统按类型短名反查等用途）。</summary>
        public IEnumerable<Type> GetRegisteredTypes() => _instances.Keys;

        /// <summary>按运行时类型筛选全部同族实例（初始化编排遍历用）。</summary>
        public IEnumerable<T> GetInstancesByType<T>()
        {
            var type = typeof(T);
            foreach (var instance in _instances.Values)
                if (type.IsInstanceOfType(instance))
                    yield return (T)instance;
        }

        public void Clear() => _instances.Clear();
    }
}
