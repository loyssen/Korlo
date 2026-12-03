using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>
    /// 通用对象池。Stack 缓存 + 工厂创建 + 租借/归还钩子；预热与容量上限可选。
    /// 引擎无关（Unity/Godot 适配层注入工厂与销毁回调）。
    /// </summary>
    public class ObjectPool<T> where T : class
    {
        private readonly Func<T> _factory;
        private readonly Action<T>? _onRent;
        private readonly Action<T>? _onReturn;
        private readonly Action<T>? _onDestroy;
        private readonly int _maxCache;
        private readonly Stack<T> _cache = new();

        public ObjectPool(Func<T> factory, int preload = 0,
            Action<T>? onRent = null, Action<T>? onReturn = null, Action<T>? onDestroy = null,
            int maxCache = int.MaxValue)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _onRent = onRent;
            _onReturn = onReturn;
            _onDestroy = onDestroy;
            _maxCache = Math.Max(0, maxCache);

            for (var i = 0; i < preload; i++)
            {
                var item = _factory();
                _onReturn?.Invoke(item);
                _cache.Push(item);
            }
        }

        /// <summary>缓存中待租借的实例数。</summary>
        public int CachedCount => _cache.Count;

        /// <summary>累计创建的实例数（观测池的扩容行为）。</summary>
        public int CreatedCount { get; private set; }

        /// <summary>租借一个实例（缓存优先， miss 时工厂新建），租出前触发 onRent。</summary>
        public T Rent()
        {
            var item = _cache.Count > 0 ? _cache.Pop() : Create();
            _onRent?.Invoke(item);
            return item;
        }

        /// <summary>归还实例（触发 onReturn）；缓存超上限时改为销毁（onDestroy）。</summary>
        public void Return(T item)
        {
            if (item == null) return;

            if (_cache.Count >= _maxCache)
            {
                _onDestroy?.Invoke(item);
                return;
            }

            _onReturn?.Invoke(item);
            _cache.Push(item);
        }

        /// <summary>清空缓存（逐个 onDestroy），已租出的实例不受影响。</summary>
        public void Clear()
        {
            while (_cache.Count > 0)
                _onDestroy?.Invoke(_cache.Pop());
        }

        private T Create()
        {
            CreatedCount++;
            return _factory();
        }
    }
}
