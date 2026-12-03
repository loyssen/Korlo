using Korlo.Core;

namespace KorloCore.Tests;

/// <summary>数据模块：预加载必须早于子级系统注册（否则子系统 OnInit 取不到数据）。</summary>
public class DataModuleCoreTests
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

    private static (Architecture arch, DataModuleCore core) Assemble(IEnumerable<ISystem> systems)
    {
        var arch = new Architecture();
        var core = new DataModuleCore();
        core.Preload(new SampleData { Value = 42 });
        core.RegisterAll(arch);                 // 模块宿主在子级系统注册前灌入数据
        foreach (var system in systems) arch.RegisterSystem(system.GetType(), system);
        arch.Initialize();
        return (arch, core);
    }

    [Fact]
    public void Preloaded_IsVisibleInChildSystemOnInit()
    {
        var probe = new DataProbeSystem();
        Assemble(new ISystem[] { probe });

        Assert.NotNull(probe.SeenInInit);
        Assert.Equal(42, probe.SeenValueInInit);
    }

    [Fact]
    public void GetByType_ReturnsPreloadedInstance()
    {
        var (arch, core) = Assemble(Array.Empty<ISystem>());

        var byType = core.GetByType(arch, typeof(SampleData));

        Assert.NotNull(byType);
        Assert.Contains(typeof(SampleData), arch.GetRegisteredDataTypes());
    }

    [Fact]
    public void Preload_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new DataModuleCore().Preload(null!));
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
public class ViewAndEffectQueueTests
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

    private static (ViewModuleCore views, EffectQueue effects) Assemble() =>
        (new ViewModuleCore(), new EffectQueue());

    [Fact]
    public void OpenClose_RunsLifecycle()
    {
        var (views, _) = Assemble();
        var view = new FakeView();
        views.Register(view);

        views.Open(typeof(FakeView));
        views.Close(typeof(FakeView));

        Assert.Equal(new[] { "open", "close" }, view.Log);
        Assert.False(views.IsOpen(typeof(FakeView)));
    }

    [Fact]
    public void EffectQueue_PlaysOneAtATime()
    {
        var (_, effects) = Assemble();
        var first = new FakeEffect();
        var second = new FakeEffect();

        effects.Enqueue(first);
        effects.Enqueue(second);
        Assert.Equal(2, effects.Count);

        effects.Tick();
        Assert.Equal(new[] { "hide", "show", "play" }, first.Log);
        Assert.DoesNotContain("play", second.Log);

        first.IsEffectEnded = true;
        effects.Tick();
        effects.Tick();
        Assert.Contains("play", second.Log);

        second.IsEffectEnded = true;
        effects.Tick();
        Assert.Equal(0, effects.Count);
    }
}

/// <summary>流程模块：多条流程线的三路驱动都要转发。</summary>
public class FlowModuleCoreTests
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

    private static (FlowModuleCore core, PhaseState state) Assemble()
    {
        var state = new PhaseState();
        var line = new TestFlow();
        line.Build(new IFlowState<Phase>[] { state }, null);

        var core = new FlowModuleCore();
        core.AddLine(line);
        return (core, state);
    }

    [Fact]
    public void UpdateLateUpdateFixedUpdate_AreForwardedToLines()
    {
        var (core, state) = Assemble();

        Assert.Equal(1, core.LineCount);
        Assert.Equal(1, state.Entered);

        core.Update();
        core.LateUpdate();
        core.FixedUpdate();

        Assert.True(state.Updated >= 1);
        Assert.True(state.LateUpdated >= 1);
        Assert.True(state.FixedUpdated >= 1);
    }
}

