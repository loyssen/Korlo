using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>
    /// 栏位规则：允许放入的物品名白名单、标签白名单与同类堆叠上限。
    /// 两种白名单都为空 = 什么都能放；非空时「命中任一条件」即放行。
    /// </summary>
    public sealed class InventorySlotDefinition
    {
        /// <summary>允许的物品名（空 = 不限）。</summary>
        public string[] AllowedNames { get; }

        /// <summary>允许的标签（空 = 不限）。</summary>
        public string[] AllowedTags { get; }

        /// <summary>本栏位内的堆叠上限。</summary>
        public int StackLimit { get; }

        public InventorySlotDefinition(int stackLimit = 1, string[]? allowedNames = null, string[]? allowedTags = null)
        {
            StackLimit = stackLimit < 1 ? 1 : stackLimit;
            AllowedNames = allowedNames ?? Array.Empty<string>();
            AllowedTags = allowedTags ?? Array.Empty<string>();
        }

        /// <summary>本栏位是否接受该物品（不看剩余容量，只看种类）。</summary>
        public bool Accepts(ItemData item)
        {
            if (item == null) return false;
            if (AllowedNames.Length == 0 && AllowedTags.Length == 0) return true;

            for (var i = 0; i < AllowedNames.Length; i++)
                if (AllowedNames[i] == item.Name) return true;

            for (var i = 0; i < AllowedTags.Length; i++)
                if (item.Prototype.HasTag(AllowedTags[i])) return true;

            return false;
        }
    }

    /// <summary>背包配置：一组栏位规则（栏位数 = 规则数）。</summary>
    public sealed class InventoryConfig
    {
        /// <summary>栏位规则（顺序即栏位下标）。</summary>
        public InventorySlotDefinition[] Slots { get; }

        public InventoryConfig(params InventorySlotDefinition[] slots)
        {
            Slots = slots ?? Array.Empty<InventorySlotDefinition>();
        }

        /// <summary>用同一规则铺满 N 个栏位。</summary>
        public static InventoryConfig Uniform(int slotCount, InventorySlotDefinition definition)
        {
            if (slotCount < 0) throw new ArgumentOutOfRangeException(nameof(slotCount));
            var slots = new InventorySlotDefinition[slotCount];
            for (var i = 0; i < slotCount; i++) slots[i] = definition;
            return new InventoryConfig(slots);
        }
    }

    /// <summary>
    /// 单个 Pawn 的背包：栏位数组 + 增删移动拆分。
    /// 语义：同种物品按栏位堆叠；放不下时返回「实际放入数量」，由调用方决定退货还是丢弃。
    /// 事件只在本体上暴露，是否转成架构事件由系统层决定（本体不持有架构引用）。
    /// </summary>
    public sealed class PawnInventory
    {
        private readonly ItemData?[] _slots;
        private readonly InventoryConfig _config;

        /// <summary>栏位变化（下标, 当前内容或 null）。UI 刷新用，不区分语义。</summary>
        public event Action<int, ItemData?>? SlotChanged;

        /// <summary>物品放入（下标, 该栏位物品, 本次实际放入数量）。堆叠合并与占用空栏位都算放入。</summary>
        public event Action<int, ItemData, int>? ItemAdded;

        /// <summary>物品移出（下标, 物品名, 本次实际移出数量）。</summary>
        public event Action<int, string, int>? ItemRemoved;

        /// <summary>栏位间移动（来源下标, 目标下标）。</summary>
        public event Action<int, int>? ItemMoved;

        /// <summary>满仓且未能放下。</summary>
        public event Action<ItemData, int>? Overflow;

        public PawnInventory(InventoryConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _slots = new ItemData?[_config.Slots.Length];
        }

        /// <summary>栏位数。</summary>
        public int SlotCount => _slots.Length;

        /// <summary>取某栏位内容（越界抛异常）。</summary>
        public ItemData? this[int index]
        {
            get
            {
                CheckIndex(index);
                return _slots[index];
            }
        }

        /// <summary>该物品还能放入多少（跨所有可接受栏位的剩余空间）。</summary>
        public int CapacityFor(ItemData item)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));

            var capacity = 0;
            for (var i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i];
                var definition = _config.Slots[i];
                if (slot == null)
                {
                    if (definition.Accepts(item)) capacity += Math.Min(definition.StackLimit, item.Prototype.MaxStack);
                }
                else if (slot.IsSameKind(item))
                {
                    capacity += Math.Max(0, Math.Min(definition.StackLimit, item.Prototype.MaxStack) - slot.Count);
                }
            }

            return capacity;
        }

        /// <summary>放入物品，返回实际放入数量（放不下时原实例数量不变，溢出经事件上报）。</summary>
        public int Add(ItemData item)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            if (item.Count <= 0) return 0;

            var remaining = item.Count;

            // 先并入同种堆叠，再占用空栏位
            for (var i = 0; i < _slots.Length && remaining > 0; i++)
            {
                var slot = _slots[i];
                if (slot == null || !slot.IsSameKind(item)) continue;
                remaining -= Merge(slot, remaining, _config.Slots[i], i);
            }

            for (var i = 0; i < _slots.Length && remaining > 0; i++)
            {
                if (_slots[i] != null || !_config.Slots[i].Accepts(item)) continue;
                var placed = Math.Min(remaining, Math.Min(_config.Slots[i].StackLimit, item.Prototype.MaxStack));
                _slots[i] = item.Prototype.CreateInstance(placed);
                remaining -= placed;
                SlotChanged?.Invoke(i, _slots[i]);
                ItemAdded?.Invoke(i, _slots[i]!, placed);
            }

            var added = item.Count - remaining;
            item.Count = remaining == 0 ? item.Count : remaining;
            if (remaining > 0) Overflow?.Invoke(item, remaining);
            return added;
        }

        private int Merge(ItemData slot, int available, InventorySlotDefinition definition, int index)
        {
            var limit = Math.Min(definition.StackLimit, slot.Prototype.MaxStack);
            var space = limit - slot.Count;
            if (space <= 0) return 0;

            var merged = Math.Min(space, available);
            slot.Count += merged;
            SlotChanged?.Invoke(index, slot);
            ItemAdded?.Invoke(index, slot, merged);
            return merged;
        }

        /// <summary>按物品名移除指定数量，返回实际移除数量。</summary>
        public int Remove(string itemName, int count)
        {
            if (string.IsNullOrEmpty(itemName)) throw new ArgumentException("物品名不能为空。", nameof(itemName));
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));

            var remaining = count;
            for (var i = 0; i < _slots.Length && remaining > 0; i++)
            {
                var slot = _slots[i];
                if (slot == null || slot.Name != itemName) continue;

                var taken = Math.Min(slot.Count, remaining);
                slot.Count -= taken;
                remaining -= taken;

                if (slot.Count == 0) _slots[i] = null;
                SlotChanged?.Invoke(i, _slots[i]);
                ItemRemoved?.Invoke(i, itemName, taken);
            }

            return count - remaining;
        }

        /// <summary>移动/交换两个栏位（目标栏位不接受时抛异常）。</summary>
        public void Move(int from, int to)
        {
            CheckIndex(from);
            CheckIndex(to);
            if (from == to) return;

            var source = _slots[from];
            if (source != null && !_config.Slots[to].Accepts(source))
                throw new InvalidOperationException($"[PawnInventory] 栏位 {to} 不接受「{source.Name}」。");

            var target = _slots[to];
            if (target != null && !_config.Slots[from].Accepts(target))
                throw new InvalidOperationException($"[PawnInventory] 栏位 {from} 不接受「{target.Name}」。");

            _slots[from] = target;
            _slots[to] = source;
            SlotChanged?.Invoke(from, _slots[from]);
            SlotChanged?.Invoke(to, _slots[to]);
            ItemMoved?.Invoke(from, to);
        }

        /// <summary>拆分：从某栏位取出指定数量，生成新实例（原栏位不足则返回 null）。</summary>
        public ItemData? Split(int index, int count)
        {
            CheckIndex(index);
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));

            var slot = _slots[index];
            if (slot == null || slot.Count < count) return null;

            var itemName = slot.Name;
            slot.Count -= count;
            var split = slot.Prototype.CreateInstance(count);
            if (slot.Count == 0) _slots[index] = null;
            SlotChanged?.Invoke(index, _slots[index]);
            ItemRemoved?.Invoke(index, itemName, count);
            return split;
        }

        /// <summary>栏位内容快照（联调/存档用）。</summary>
        public IEnumerable<ItemData?> Snapshot()
        {
            for (var i = 0; i < _slots.Length; i++) yield return _slots[i];
        }

        private void CheckIndex(int index)
        {
            if (index < 0 || index >= _slots.Length)
                throw new ArgumentOutOfRangeException(nameof(index), $"栏位下标 {index} 越界（共 {_slots.Length} 个）。");
        }
    }
}
