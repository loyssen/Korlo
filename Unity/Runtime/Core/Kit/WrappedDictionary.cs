using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>
    /// 字典包装。读取不存在的键时按默认工厂填充（工厂返回非 null 则写回缓存）；
    /// 未配置工厂时返回 default(V)。
    /// </summary>
    public class WrappedDictionary<K, V> where K : notnull
    {
        private readonly Dictionary<K, V> _dictionary = new();
        private readonly Func<V>? _defaultGenerate;

        public WrappedDictionary() { }

        /// <summary>读取不存在的键时用 defaultGenerate 填充。</summary>
        public WrappedDictionary(Func<V> defaultGenerate) => _defaultGenerate = defaultGenerate;

        public int Count => _dictionary.Count;

        public Dictionary<K, V>.KeyCollection Keys => _dictionary.Keys;

        public Dictionary<K, V>.ValueCollection Values => _dictionary.Values;

        internal Dictionary<K, V> InternalDict => _dictionary;

        public bool HasKey(K key) => _dictionary.ContainsKey(key);

        public bool TryGet(K key, out V value) => _dictionary.TryGetValue(key, out value!);

        public bool Remove(K key) => _dictionary.Remove(key);

        public void Clear() => _dictionary.Clear();

        public V this[K key]
        {
            get
            {
                if (_dictionary.TryGetValue(key, out var result))
                    return result!;

                if (_defaultGenerate != null)
                {
                    result = _defaultGenerate.Invoke();
                    if (result != null)
                        _dictionary.TryAdd(key, result);
                }

                return result!;
            }
            set => _dictionary[key] = value;
        }
    }
}
