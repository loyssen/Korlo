using Korlo.Core;

namespace KorloCore.Tests;

/// <summary>背包：栏位规则、堆叠、增删移动拆分的边界。</summary>
public class InventoryTests
{
    private static ItemPrototype Potion(int maxStack = 5) => new("potion", "药水", maxStack, "consumable");
    private static ItemPrototype Turret() => new("turret_part", "炮塔零件", 1, "part");

    [Fact]
    public void Add_StacksWithinSlotLimit_AndReturnsPlacedCount()
    {
        var inventory = new PawnInventory(InventoryConfig.Uniform(2, new InventorySlotDefinition(stackLimit: 5)));
        var potion = Potion(5);

        var placed = inventory.Add(potion.CreateInstance(7));

        Assert.Equal(7, placed);
        Assert.Equal(5, inventory[0]!.Count);
        Assert.Equal(2, inventory[1]!.Count);
    }

    [Fact]
    public void Add_WhenFull_ReportsOverflow_AndLeavesRemainder()
    {
        var inventory = new PawnInventory(InventoryConfig.Uniform(1, new InventorySlotDefinition(stackLimit: 3)));
        ItemData? overflowed = null;
        var overflowCount = 0;
        inventory.Overflow += (item, overflow) =>
        {
            overflowed = item;
            overflowCount = overflow;
        };

        var placed = inventory.Add(Potion(3).CreateInstance(5));

        Assert.Equal(3, placed);
        Assert.Equal(2, overflowCount);
        Assert.NotNull(overflowed);
    }

    [Fact]
    public void SlotRule_RejectsDisallowedItemKind()
    {
        var config = new InventoryConfig(
            new InventorySlotDefinition(stackLimit: 9, allowedTags: new[] { "consumable" }));
        var inventory = new PawnInventory(config);

        var placed = inventory.Add(Turret().CreateInstance(1));

        Assert.Equal(0, placed);
        Assert.Null(inventory[0]);
    }

    [Fact]
    public void Remove_AndMove_AndSplit_BehaveAsSpecified()
    {
        var inventory = new PawnInventory(InventoryConfig.Uniform(3, new InventorySlotDefinition(stackLimit: 9)));
        inventory.Add(Potion(9).CreateInstance(4));

        Assert.Equal(2, inventory.Remove("potion", 2));
        Assert.Equal(2, inventory[0]!.Count);

        var split = inventory.Split(0, 1);
        Assert.NotNull(split);
        Assert.Equal(1, split!.Count);
        Assert.Equal(1, inventory[0]!.Count);

        inventory[0]!.Count = 2;
        inventory.Move(0, 2);
        Assert.Null(inventory[0]);
        Assert.NotNull(inventory[2]);
    }

    [Fact]
    public void CapacityFor_CountsRemainingRoom()
    {
        var inventory = new PawnInventory(InventoryConfig.Uniform(2, new InventorySlotDefinition(stackLimit: 4)));
        var potion = Potion(4);

        Assert.Equal(8, inventory.CapacityFor(potion.CreateInstance(1)));

        inventory.Add(potion.CreateInstance(3));
        Assert.Equal(5, inventory.CapacityFor(potion.CreateInstance(1)));
    }

    [Fact]
    public void Events_CarrySemanticCounts_NotSlotTotals()
    {
        var inventory = new PawnInventory(InventoryConfig.Uniform(2, new InventorySlotDefinition(stackLimit: 9)));
        var added = new List<(int slot, int count)>();
        var removed = new List<(string name, int count)>();
        var moved = new List<(int from, int to)>();
        inventory.ItemAdded += (slot, _, count) => added.Add((slot, count));
        inventory.ItemRemoved += (_, name, count) => removed.Add((name, count));
        inventory.ItemMoved += (from, to) => moved.Add((from, to));

        // 第一次放入 3：新增量 3
        inventory.Add(Potion(9).CreateInstance(3));
        // 第二次放入 2：堆叠合并，新增量必须是 2（不是合并后的总数 5）
        inventory.Add(Potion(9).CreateInstance(2));

        Assert.Equal(new[] { 3, 2 }, added.Select(x => x.count));
        Assert.All(added, x => Assert.Equal(0, x.slot));

        inventory.Move(0, 1);
        Assert.Equal(new[] { (0, 1) }, moved);

        inventory.Remove("potion", 4);
        Assert.Equal(new[] { ("potion", 4) }, removed);

        var split = inventory.Split(1, 1);
        Assert.NotNull(split);
        Assert.Equal(("potion", 1), removed[^1]);
    }

    [Fact]
    public void Model_AssignTwice_Throws()
    {
        var model = new InventoryModel();
        var pawn = new FakePawn();

        model.Assign(pawn, InventoryConfig.Uniform(1, new InventorySlotDefinition()));

        Assert.Throws<InvalidOperationException>(
            () => model.Assign(pawn, InventoryConfig.Uniform(1, new InventorySlotDefinition())));
        Assert.True(model.Unassign(pawn));
        Assert.Null(model.Find(pawn));
    }

    private class FakePawn : IPawn
    {
        public PawnLifetime Lifetime { get; } = new();
        public Type? PoolType { get; set; }
        public string PoolName { get; set; } = string.Empty;
        public void OnSpawn() { }
        public void OnDespawn() { }
    }
}

/// <summary>调试模块：通道与等级两道闸门。</summary>
public class DebugModuleCoreTests
{
    [Fact]
    public void Write_RespectsChannelAndLevel()
    {
        var core = new DebugModuleCore();
        var written = new List<string>();
        core.Sink = (level, channel, message) => written.Add($"{level}:{channel}:{message}");

        core.Write(DebugLevel.Info, "Flow", "a");       // 默认全放行
        Assert.Single(written);

        core.SetChannel("Flow", false);
        core.Write(DebugLevel.Info, "Flow", "b");       // 通道关闭
        Assert.Single(written);

        core.SetChannel("Flow", true);
        core.SetLevels(DebugLevel.Error);
        core.Write(DebugLevel.Info, "Flow", "c");       // 等级过滤
        Assert.Single(written);

        core.Write(DebugLevel.Error, "Flow", "d");
        Assert.Equal(2, written.Count);
    }

    [Fact]
    public void UnregisteredChannel_IsControlledByPolicy()
    {
        var core = new DebugModuleCore { AllowUnregisteredChannels = false };
        var count = 0;
        core.Sink = (_, _, _) => count++;

        core.Write(DebugLevel.Info, "Unknown", "x");
        Assert.Equal(0, count);
    }
}
