using Korlo.Core;

namespace KorloCore.Tests;

/// <summary>数据模块：预加载必须早于子级系统注册（否则子系统 OnInit 取不到数据）。</summary>
public class DataModuleBaseTests
{
    private class SampleData : AbstractData
    {
        public int Value { get; set; } = 7;
        protected override void OnInit() { }
    }

    private class DataProbeSystem : AbstractSystem
    {
        public SampleData? SeenInInit;
        public int? SeenValueInInit;

        protected override void OnInit()
        {
            SeenInInit = this.GetData<SampleData>();
            SeenValueInInit = SeenInInit?.Value;
        }
    }

    private class TestDataModule : DataModuleBase
    {
        public TestDataModule()
        {
            Preload(new SampleData { Value = 42 });
        }
    }

    private static (Architecture arch, TestDataModule module) Assemble(Action<TestDataModule> add)
    {
        var arch = new Architecture();
        var module = new TestDataModule();
        add(module);
        arch.RegisterModule(module);
        arch.Initialize();
        return (arch, module);
    }

    [Fact]
    public void Preloaded_IsVisibleInChildSystemOnInit()
    {
        var probe = new DataProbeSystem();
        var (_, _) = Assemble(m => m.AddSystem(probe));

        Assert.NotNull(probe.SeenInInit);
        Assert.Equal(42, probe.SeenValueInInit);
    }

    [Fact]
    public void GetAndGetByType_ReturnSameInstance()
    {
        var (_, module) = Assemble(_ => { });

        var byGeneric = module.Get<SampleData>();
        var byType = module.GetByType(typeof(SampleData));

        Assert.Same(byGeneric, byType);
        Assert.Contains(typeof(SampleData), module.RegisteredTypes);
    }

    [Fact]
    public void Preload_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new ThrowingModule());
    }

    private class ThrowingModule : DataModuleBase
    {
        public ThrowingModule() => Preload(null!);
    }
}

/// <summary>对象池模块：池边界上必须触发 OnSpawn/OnDespawn，且代次正确失效。</summary>
public class PawnModuleCoreTests
{
    private class FakePawn : IPawn
    {
        public PawnLifetime Lifetime { get; } = new();
        public Type? PoolType { get; set; }
        public string PoolName { get; set; } = string.Empty;

        public readonly List<string> Log = new();
        public int SpawnCount => Log.Count(x => x == "spawn");

        public void OnSpawn() => Log.Add("spawn");
        public void OnDespawn() => Log.Add("despawn");
    }

    [Fact]
    public void SpawnAndDespawn_RunLifecycleHooks()
    {
        var core = new PawnModuleCore();
        core.Register<FakePawn>("Pawn", () => new FakePawn(), preload: 1);

        var pawn = (FakePawn)core.Spawn<FakePawn>("Pawn")!;

        Assert.Equal(new[] { "spawn" }, pawn.Log);
        Assert.True(pawn.Lifetime.IsActive);

        core.Despawn(pawn);

        Assert.Equal(new[] { "spawn", "despawn" }, pawn.Log);
        Assert.False(pawn.Lifetime.IsActive);
    }

    [Fact]
    public void Respawn_ReusesInstance_AndBumpsLifetimeVersion()
    {
        var core = new PawnModuleCore();
        core.Register<FakePawn>("Pawn", () => new FakePawn(), preload: 1);

        var first = (FakePawn)core.Spawn<FakePawn>("Pawn")!;
        var firstVersion = first.Lifetime.Version;
        core.Despawn(first);

        var second = (FakePawn)core.Spawn<FakePawn>("Pawn")!;

        Assert.Same(first, second);
        Assert.Equal(firstVersion + 1, second.Lifetime.Version);
        Assert.Equal(2, second.SpawnCount);
    }

    [Fact]
    public void GroupSpawn_WithUnderscoreNames_HitsRegisteredVariant()
    {
        var core = new PawnModuleCore(random: new Random(1234));
        core.Register<FakePawn>("Enemy_01", () => new FakePawn());
        core.Register<FakePawn>("Enemy_02", () => new FakePawn());

        for (var i = 0; i < 8; i++)
        {
            var pawn = core.Spawn<FakePawn>("Enemy");
            Assert.NotNull(pawn);
            Assert.StartsWith("Enemy_", pawn!.PoolName);
            core.Despawn(pawn);
        }
    }

    [Fact]
    public void Spawn_Unregistered_ReturnsNull()
    {
        var core = new PawnModuleCore();
        Assert.Null(core.Spawn<FakePawn>("Nope"));
    }
}

/// <summary>视觉模块：模块入口的开合语义与特效队列顺序。</summary>
public class ViewModuleBaseTests
{
    private class FakeView : IView
    {
        public bool IsOpenState { get; set; }
        public int PlayerId { get; set; }
        public readonly List<string> Log = new();

        public void OnOpen() => Log.Add("open");
        public void OnShow() => Log.Add("show");
        public void OnClose() => Log.Add("close");
        public void OnHide() => Log.Add("hide");
    }

    private class FakeEffect : IQueuedEffect
    {
        public bool IsEffectReady { get; set; } = true;
        public bool IsEffectEnded { get; set; }
        public readonly List<string> Log = new();

        public void Play() => Log.Add("play");
        public void SetActive(bool active) => Log.Add(active ? "show" : "hide");
    }

    private class TestViewModule : ViewModuleBase
    {
        protected override void OnInit() { }
    }

    private static TestViewModule Assemble()
    {
        var arch = new Architecture();
        var module = new TestViewModule();
        arch.RegisterModule(module);
        arch.Initialize();
        return module;
    }

    [Fact]
    public void OpenClose_RunsLifecycleThroughModule()
    {
        var module = Assemble();
        var view = new FakeView();
        module.Register(view);

        module.Open(typeof(FakeView));
        module.Close(typeof(FakeView));

        Assert.Equal(new[] { "open", "close" }, view.Log);
        Assert.False(module.IsOpen(typeof(FakeView)));
    }

    [Fact]
    public void EffectQueue_PlaysOneAtATime()
    {
        var module = Assemble();
        var first = new FakeEffect();
        var second = new FakeEffect();

        module.EnqueueEffect(first);
        module.EnqueueEffect(second);
        Assert.Equal(2, module.PendingEffects);

        module.TickEffects();
        Assert.Equal(new[] { "hide", "show", "play" }, first.Log);
        Assert.DoesNotContain("play", second.Log); // 入队即隐藏，但还没轮到播

        first.IsEffectEnded = true;
        module.TickEffects();               // 队首播完 → 出队（本帧不启动下一个）
        module.TickEffects();               // 下一个成为队首 → 播放
        Assert.Contains("play", second.Log);

        second.IsEffectEnded = true;
        module.TickEffects();
        Assert.Equal(0, module.PendingEffects);
    }
}

/// <summary>流程模块：多条流程线的三路驱动都要转发。</summary>
public class FlowModuleBaseTests
{
    public enum Phase
    {
        Idle,
        Running,
    }

    private class PhaseState : IFlowState<Phase>
    {
        public Phase State => Phase.Idle;
        public FlowTransition<Phase>[]? Transitions => null;
        public Func<Phase, Phase, bool>[]? TransitionConditions => null;

        public int Entered;
        public int Updated;
        public int LateUpdated;
        public int FixedUpdated;

        public void OnEnter() => Entered++;
        public void OnExit() { }
        public void OnUpdate() => Updated++;
        public void OnLateUpdate() => LateUpdated++;
        public void OnFixedUpdate() => FixedUpdated++;
    }

    private class TestFlow : FlowLineBase<Phase>
    {
        public TestFlow() : base(Phase.Idle) { }
    }

    private class TestFlowModule : FlowModuleBase
    {
        protected override void OnInit() { }

        public void Attach(TestFlow line) => AddLine(line);
    }

    [Fact]
    public void UpdateLateUpdateFixedUpdate_AreForwardedToLines()
    {
        var state = new PhaseState();
        var line = new TestFlow();
        line.Build(new IFlowState<Phase>[] { state }, null);

        var arch = new Architecture();
        var module = new TestFlowModule();
        module.Attach(line);
        arch.RegisterModule(module);
        arch.Initialize();

        Assert.Equal(1, module.LineCount);
        Assert.Equal(1, state.Entered);

        module.UpdateLines();
        module.LateUpdateLines();
        module.FixedUpdateLines();

        Assert.True(state.Updated >= 1);
        Assert.True(state.LateUpdated >= 1);
        Assert.True(state.FixedUpdated >= 1);
    }
}
