using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>
    /// 无序快速列表——插入、按索引删除均为 O(1)，遍历最快。
    /// 注意：不保证元素顺序（删除时将末尾元素交换到删除位置）。
    /// </summary>
    public class FastList<T> : IEnumerable<T>, IReadOnlyCollection<T>, IReadOnlyList<T>
    {
        private T[] _items;
        private int _count;
        private int _version; // 迭代器版本检查

        public FastList(int capacity = 4)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _items = new T[capacity];
        }

        public FastList(IEnumerable<T> collection)
        {
            _items = new T[4];
            AddRange(collection);
        }

        /// <summary>实际元素个数</summary>
        public int Count => _count;

        /// <summary>当前内部数组容量</summary>
        public int Capacity => _items.Length;

        /// <summary>索引器（O(1)，带边界检查）</summary>
        public T this[int index]
        {
            get
            {
                ValidateIndex(index);
                return _items[index];
            }
            set
            {
                ValidateIndex(index);
                _items[index] = value;
                _version++;
            }
        }

        public bool Contains(T item)
        {
            for (var i = 0; i < _count; i++)
            {
                if (Equals(item, _items[i]))
                    return true;
            }

            return false;
        }

        /// <summary>尾部添加（均摊 O(1)）</summary>
        public void Add(T item)
        {
            EnsureCapacity(_count + 1);
            _items[_count] = item;
            _count++;
            _version++;
        }

        public void AddRange(IEnumerable<T> collection)
        {
            foreach (var item in collection)
                Add(item);
        }

        public FastList<T> FindAll(Predicate<T> predicate)
        {
            var result = new FastList<T>();
            for (var i = 0; i < _count; i++)
            {
                if (predicate?.Invoke(_items[i]) ?? false)
                    result.Add(_items[i]);
            }

            return result;
        }

        public int RemoveAll(Predicate<T> predicate)
        {
            var count = 0;
            for (var i = _count - 1; i >= 0; i--)
            {
                if (predicate?.Invoke(_items[i]) ?? false)
                {
                    RemoveAt(i);
                    count++;
                }
            }

            return count;
        }

        public T Find(Predicate<T> predicate)
        {
            for (var i = 0; i < _count; i++)
            {
                if (predicate?.Invoke(_items[i]) ?? false)
                    return _items[i];
            }

            return default!;
        }

        public int IndexOf(T element)
        {
            for (var i = 0; i < _count; i++)
            {
                if (Equals(_items[i], element))
                    return i;
            }

            return -1;
        }

        public bool Remove(T element)
        {
            if (element == null) throw new ArgumentNullException(nameof(element));
            var index = IndexOf(element);
            if (index < 0) return false;
            RemoveAt(index);
            return true;
        }

        /// <summary>删除指定索引元素（O(1)，末尾元素交换覆盖）</summary>
        public void RemoveAt(int index)
        {
            ValidateIndex(index);

            var lastIndex = _count - 1;
            if (index != lastIndex)
                _items[index] = _items[lastIndex];

            _items[lastIndex] = default!; // 释放引用助 GC
            _count--;
            _version++;
        }

        /// <summary>清空元素。</summary>
        /// <param name="clearArray">是否复位底层数组（清引用助 GC）</param>
        public void Clear(bool clearArray = true)
        {
            if (clearArray)
                Array.Clear(_items, 0, _count);
            _count = 0;
            _version++;
        }

        /// <summary>遍历（修改即失效，抛出异常）</summary>
        public IEnumerator<T> GetEnumerator()
        {
            var startVersion = _version;
            for (var i = 0; i < _count; i++)
            {
                if (_version != startVersion)
                    throw new InvalidOperationException("集合已被修改");
                yield return _items[i];
            }
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

        private void EnsureCapacity(int min)
        {
            if (min <= _items.Length) return;
            var newCapacity = _items.Length == 0 ? 4 : _items.Length * 2;
            if (newCapacity < min) newCapacity = min;
            Array.Resize(ref _items, newCapacity);
        }

        private void ValidateIndex(int index)
        {
            if (index < 0 || index >= _count)
                throw new ArgumentOutOfRangeException(nameof(index),
                    $"索引 {index} 越界（Count={_count}）。");
        }
    }

    public static class FastListExtensions
    {
        /// <summary>将当前迭代对象转换为快速无序列表。</summary>
        public static FastList<TSource> ToFastList<TSource>(this IEnumerable<TSource> source) =>
            new(source);
    }
}
