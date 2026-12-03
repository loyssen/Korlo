using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>
    /// 物品原型（静态定义）：名字相同即视为同种物品。
    /// 标签用于栏位规则匹配（例如「消耗品」「塔零件」），不必为每种物品写一次白名单。
    /// </summary>
    public sealed class ItemPrototype
    {
        /// <summary>稳定标识（同种物品的唯一键；改名等于换物品）。</summary>
        public string Name { get; }

        /// <summary>可读名（只用于展示）。</summary>
        public string DisplayName { get; }

        /// <summary>分类标签（栏位白名单可据此放行）。</summary>
        public string[] Tags { get; }

        /// <summary>单个栏位内允许的堆叠上限（&lt;= 1 表示不可堆叠）。</summary>
        public int MaxStack { get; }

        public ItemPrototype(string name, string displayName = "", int maxStack = 1, params string[] tags)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("物品原型必须有名字。", nameof(name));
            Name = name;
            DisplayName = string.IsNullOrEmpty(displayName) ? name : displayName;
            MaxStack = maxStack < 1 ? 1 : maxStack;
            Tags = tags ?? Array.Empty<string>();
        }

        /// <summary>生成一个运行时实例（各自带状态，互不影响）。</summary>
        public ItemData CreateInstance(int count = 1)
        {
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count), "实例数量必须 >= 1。");
            return new ItemData(this, count);
        }

        /// <summary>是否带某个标签。</summary>
        public bool HasTag(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return false;
            for (var i = 0; i < Tags.Length; i++)
                if (Tags[i] == tag) return true;
            return false;
        }
    }

    /// <summary>运行时物品实例：原型 + 数量 + 各自的状态差异（由游戏层扩展子类）。</summary>
    public class ItemData
    {
        /// <summary>所属原型。</summary>
        public ItemPrototype Prototype { get; }

        /// <summary>当前数量（同一实例内堆叠）。</summary>
        public int Count { get; internal set; }

        public ItemData(ItemPrototype prototype, int count = 1)
        {
            Prototype = prototype ?? throw new ArgumentNullException(nameof(prototype));
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count), "实例数量必须 >= 1。");
            Count = count;
        }

        /// <summary>原型名（同种判定用）。</summary>
        public string Name => Prototype.Name;

        /// <summary>是否与另一实例同种。</summary>
        public bool IsSameKind(ItemData? other) =>
            other != null && string.Equals(other.Prototype.Name, Prototype.Name, StringComparison.Ordinal);

        public override string ToString() => $"{Name}×{Count}";
    }

    /// <summary>物品库：按名字查原型（KFramework 的 ItemDatabase）。</summary>
    public sealed class ItemDatabase
    {
        private readonly Dictionary<string, ItemPrototype> _byName = new(StringComparer.Ordinal);

        /// <summary>登记原型（同名覆盖并告警）。</summary>
        public void Register(ItemPrototype prototype)
        {
            if (prototype == null) throw new ArgumentNullException(nameof(prototype));
            if (_byName.ContainsKey(prototype.Name))
                KorloLog.Warning($"[ItemDatabase] 物品「{prototype.Name}」已登记，将被覆盖");
            _byName[prototype.Name] = prototype;
        }

        /// <summary>按名字查原型（未登记返回 null）。</summary>
        public ItemPrototype? Find(string name) =>
            name != null && _byName.TryGetValue(name, out var prototype) ? prototype : null;

        /// <summary>按名字取原型（未登记抛异常——不给静默兜底）。</summary>
        public ItemPrototype Get(string name) =>
            Find(name) ?? throw new InvalidOperationException($"[ItemDatabase] 物品「{name}」未登记。");

        /// <summary>已登记的原型（调试观测）。</summary>
        public IEnumerable<ItemPrototype> All => _byName.Values;
    }
}
