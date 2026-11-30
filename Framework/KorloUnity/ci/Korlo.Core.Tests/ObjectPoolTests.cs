using Korlo.Core;

namespace KorloCore.Tests;

public class ObjectPoolTests
{
    private class Pooled : IPooled
    {
        public Type? PoolType { get; set; }
        public string PoolName { get; set; } = string.Empty;
        public int Rents;
        public int Returns;
    }

    [Fact]
    public void Rent_MissCreates_HitReuses()
    {
        var created = 0;
        var pool = new ObjectPool<Pooled>(() => { created++; return new Pooled(); });

        var a = pool.Rent();
        Assert.Equal(1, created);
        Assert.Equal(0, pool.CachedCount);

        pool.Return(a);
        var b = pool.Rent();
        Assert.Same(a, b); // 复用，不新建
        Assert.Equal(1, created);
    }

    [Fact]
    public void Preload_FillsCache()
    {
        var created = 0;
        var pool = new ObjectPool<Pooled>(() => { created++; return new Pooled(); }, preload: 3);

        Assert.Equal(3, created);
        Assert.Equal(3, pool.CachedCount);
    }

    [Fact]
    public void Hooks_FireOnRentAndReturn()
    {
        var item = new Pooled();
        var pool = new ObjectPool<Pooled>(() => item,
            onRent: p => p.Rents++, onReturn: p => p.Returns++);

        var rented = pool.Rent();
        pool.Return(rented);

        Assert.Equal(1, rented.Rents);
        Assert.Equal(1, rented.Returns);
    }

    [Fact]
    public void MaxCache_OverflowDestroys()
    {
        var destroyed = new List<Pooled>();
        var pool = new ObjectPool<Pooled>(() => new Pooled(),
            onDestroy: p => destroyed.Add(p), maxCache: 1);

        var a = pool.Rent();
        var b = pool.Rent();
        pool.Return(a); // 入缓存
        pool.Return(b); // 超上限 → 销毁

        Assert.Single(destroyed);
        Assert.Same(b, destroyed[0]);
        Assert.Equal(1, pool.CachedCount);
    }

    [Fact]
    public void Clear_DestroysCachedOnly()
    {
        var destroyed = 0;
        var pool = new ObjectPool<Pooled>(() => new Pooled(),
            preload: 2, onDestroy: _ => destroyed++);

        var rented = pool.Rent(); // 租出的不受 Clear 影响（缓存剩 1）
        pool.Clear();

        Assert.Equal(1, destroyed);
        Assert.Equal(0, pool.CachedCount);
    }
}

public class TypedPoolHubTests
{
    private class Pawn : IPooled
    {
        public Type? PoolType { get; set; }
        public string PoolName { get; set; } = string.Empty;
    }

    private class Fish : Pawn
    {
    }

    private class Shark : Fish
    {
    }

    [Fact]
    public void DoubleKey_SpawnAndDespawn_Roundtrip()
    {
        var hub = new TypedPoolHub<Pawn>();
        hub.Register<Fish>("clown", () => new Fish());

        var a = hub.Spawn<Fish>("clown");
        Assert.NotNull(a);
        Assert.Equal(typeof(Fish), a!.PoolType);
        Assert.Equal("clown", a.PoolName);

        hub.Despawn(a);
        var b = hub.Spawn<Fish>("clown");
        Assert.Same(a, b); // 池复用
    }

    [Fact]
    public void CategoryKey_SharesPool()
    {
        var hub = new TypedPoolHub<Pawn>();
        // Shark 注册但挂 Fish 分类键 → Spawn<Shark> 与 Spawn<Fish> 同名共享同一池
        hub.Register<Shark>("hunter", () => new Shark(), categoryType: typeof(Fish));

        var bySub = hub.Spawn<Shark>("hunter");
        hub.Despawn(bySub);
        var byCat = hub.Spawn<Fish>("hunter"); // 分类键取到同一池的同一实例
        Assert.Same(bySub, byCat);
    }

    [Fact]
    public void GroupSpawn_WeightZeroNeverPicked()
    {
        var hub = new TypedPoolHub<Pawn>(random: new Random(42));
        hub.Register<Fish>("fishA_01", () => new Fish(), weight: 1);
        hub.Register<Fish>("fishA_02", () => new Fish(), weight: 0); // 永不随机出现

        for (var i = 0; i < 100; i++)
        {
            var picked = hub.Spawn<Fish>("fishA");
            Assert.Equal("fishA_01", picked!.PoolName); // 回收键=实际变体名
        }
    }

    [Fact]
    public void GroupSpawn_WeightedDistribution()
    {
        var hub = new TypedPoolHub<Pawn>(random: new Random(7));
        hub.Register<Fish>("w_9", () => new Fish(), weight: 9);
        hub.Register<Fish>("w_1", () => new Fish(), weight: 1);

        var count9 = 0;
        for (var i = 0; i < 1000; i++)
        {
            var picked = hub.Spawn<Fish>("w");
            if (picked!.PoolName == "w_9") count9++;
        }

        // 9:1 权重 → 约 900（±5% 容差）
        Assert.InRange(count9, 855, 945);
    }

    [Fact]
    public void GroupSpawn_AllZeroWeights_FallsBackUniform()
    {
        var hub = new TypedPoolHub<Pawn>(random: new Random(1));
        hub.Register<Fish>("uni_a", () => new Fish(), weight: 0);
        hub.Register<Fish>("uni_b", () => new Fish(), weight: 0);

        var names = new HashSet<string>();
        for (var i = 0; i < 100; i++)
            names.Add(hub.Spawn<Fish>("uni")!.PoolName);

        Assert.Equal(2, names.Count); // 均匀回退：两个都能出现
    }

    [Fact]
    public void ExactSpawn_BypassesGroup()
    {
        var hub = new TypedPoolHub<Pawn>(random: new Random(42));
        hub.Register<Fish>("fishA_01", () => new Fish(), weight: 0);
        hub.Register<Fish>("fishA_02", () => new Fish(), weight: 0);

        // 精确名不受权重 0 影响
        Assert.Equal("fishA_01", hub.Spawn<Fish>("fishA_01")!.PoolName);
    }

    [Fact]
    public void Spawn_Unregistered_ReturnsNullWithLog()
    {
        var errors = new List<string>();
        KorloLog.ErrorSink = m => errors.Add(m);
        try
        {
            var hub = new TypedPoolHub<Pawn>();
            Assert.Null(hub.Spawn<Fish>("nope"));
            Assert.Single(errors);
        }
        finally
        {
            KorloLog.ErrorSink = m => Console.WriteLine(m);
        }
    }

    [Fact]
    public void Despawn_UnknownKey_Destroys()
    {
        var destroyed = new List<Pawn>();
        var hub = new TypedPoolHub<Pawn>(onDestroy: p => destroyed.Add(p));

        var orphan = new Fish(); // 无注册键
        hub.Despawn(orphan);

        Assert.Same(orphan, destroyed.Single());
    }

    [Fact]
    public void Reregister_OverwritesWithWarning()
    {
        var warnings = new List<string>();
        KorloLog.WarningSink = m => warnings.Add(m);
        try
        {
            var hub = new TypedPoolHub<Pawn>();
            hub.Register<Fish>("dup", () => new Fish());
            hub.Register<Fish>("dup", () => new Shark());

            var spawned = hub.Spawn<Fish>("dup");
            Assert.IsType<Shark>(spawned); // 覆盖为新工厂
            Assert.Single(warnings);
        }
        finally
        {
            KorloLog.WarningSink = m => Console.WriteLine(m);
        }
    }
}
