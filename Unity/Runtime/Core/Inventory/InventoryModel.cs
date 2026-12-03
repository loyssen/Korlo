using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>物品放入背包（架构事件）。</summary>
    public sealed class ItemAddedEvent
    {
        public IPawn Pawn = null!;
        public int Slot;
        public ItemData Item = null!;
        public int Count;
    }

    /// <summary>物品移出背包（架构事件）。</summary>
    public sealed class ItemRemovedEvent
    {
        public IPawn Pawn = null!;
        public string ItemName = string.Empty;
        public int Count;
    }

    /// <summary>栏位间移动（架构事件）。</summary>
    public sealed class ItemMovedEvent
    {
        public IPawn Pawn = null!;
        public int From;
        public int To;
    }

    /// <summary>满仓放不下（架构事件）。</summary>
    public sealed class InventoryFullEvent
    {
        public IPawn Pawn = null!;
        public ItemData Item = null!;
        public int Overflow;
    }

    /// <summary>
    /// 背包数据容器（IData）：全局唯一的 Pawn → 背包映射。
    /// 池化对象回收时必须注销（否则「已回收对象」当字典键会泄漏）。
    /// </summary>
    public sealed class InventoryModel : AbstractData
    {
        private readonly Dictionary<IPawn, PawnInventory> _byPawn = new();

        /// <summary>已分配背包的数量（调试观测）。</summary>
        public int Count => _byPawn.Count;

        /// <summary>为 Pawn 开背包（重复分配抛异常——先收回再重开）。</summary>
        public void Assign(IPawn pawn, InventoryConfig config)
        {
            if (pawn == null) throw new ArgumentNullException(nameof(pawn));
            if (_byPawn.ContainsKey(pawn))
                throw new InvalidOperationException("[InventoryModel] 该 Pawn 已有背包，请先 Unassign。");
            _byPawn[pawn] = new PawnInventory(config);
        }

        /// <summary>收回背包（不存在时返回 false）。</summary>
        public bool Unassign(IPawn pawn) => pawn != null && _byPawn.Remove(pawn);

        /// <summary>取背包（未分配返回 null）。</summary>
        public PawnInventory? Find(IPawn pawn) =>
            pawn != null && _byPawn.TryGetValue(pawn, out var inventory) ? inventory : null;

        /// <summary>取背包（未分配抛异常——不给静默兜底）。</summary>
        public PawnInventory Get(IPawn pawn) =>
            Find(pawn) ?? throw new InvalidOperationException("[InventoryModel] 该 Pawn 还没有背包。");

        protected override void OnInit()
        {
        }
    }

    /// <summary>
    /// 背包系统基类：编排背包操作并把本体事件转成架构事件（UI/任务系统订阅事件，不直接读容器）。
    /// 池化 Pawn 回收时调用 <see cref="Release"/>，避免池对象当字典键泄漏。
    /// </summary>
    public abstract class InventorySystemBase : AbstractSystem
    {
        /// <summary>背包数据容器（须在模块预加载阶段注册）。</summary>
        protected InventoryModel Model => this.GetData<InventoryModel>();

        /// <summary>为 Pawn 开背包并挂上事件转发。</summary>
        public PawnInventory Assign(IPawn pawn, InventoryConfig config)
        {
            Model.Assign(pawn, config);
            var inventory = Model.Get(pawn);

            // 精确事件转发：SlotChanged 只是「栏位变了」，不区分放入/移出/移动，不能拿来当业务事件。
            inventory.ItemAdded += (slot, item, count) =>
                this.SendEvent(new ItemAddedEvent { Pawn = pawn, Slot = slot, Item = item, Count = count });

            inventory.ItemRemoved += (slot, itemName, count) =>
                this.SendEvent(new ItemRemovedEvent { Pawn = pawn, ItemName = itemName, Count = count });

            inventory.ItemMoved += (from, to) =>
                this.SendEvent(new ItemMovedEvent { Pawn = pawn, From = from, To = to });

            inventory.Overflow += (item, overflow) =>
                this.SendEvent(new InventoryFullEvent { Pawn = pawn, Item = item, Overflow = overflow });

            return inventory;
        }

        /// <summary>收回背包（Pawn 回收时调用）。</summary>
        public bool Release(IPawn pawn) => Model.Unassign(pawn);

        /// <summary>向 Pawn 加入物品，返回实际放入数量。</summary>
        public int AddTo(IPawn pawn, ItemData item) => Model.Get(pawn).Add(item);

        /// <summary>从 Pawn 移除物品，返回实际移除数量。</summary>
        public int RemoveFrom(IPawn pawn, string itemName, int count) => Model.Get(pawn).Remove(itemName, count);

        /// <summary>查询余量（不改变状态）。</summary>
        public int CapacityFor(IPawn pawn, ItemData item) => Model.Get(pawn).CapacityFor(item);

        protected override void OnInit()
        {
        }
    }
}
