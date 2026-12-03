using Korlo.Core;

namespace KorloCore.Tests;

// ---- 测试夹具 ----

public class FlowTestDomain : AbstractData
{
    public BindableProperty<int> Count = new(0);
    public BindableProperty<float> Ratio = new(0.5f);
    public BindableProperty<bool> Flag = new(false);
    public int PlainField = 3;

    private readonly Dictionary<string, object> _subModels = new()
    {
        ["player1"] = new FlowSubModel(),
    };

    public override object? GetSubModel(string index) =>
        _subModels.TryGetValue(index, out var sub) ? sub : null;

    protected override void OnInit()
    {
    }
}

public class FlowSubModel
{
    public BindableProperty<int> SubCount = new(0);
}

public enum TestFlowState
{
    Idle,
    Running,
    Done,
}

/// <summary>测试流程状态：记录回调轨迹。</summary>
public class TestFlowStateNode : IFlowState<TestFlowState>
{
    public TestFlowState State { get; }
    public FlowTransition<TestFlowState>[]? Transitions { get; set; }
    public Func<TestFlowState, TestFlowState, bool>[]? TransitionConditions { get; set; }
    public readonly List<string> Log;

    public TestFlowStateNode(TestFlowState state, List<string> log) => (State, Log) = (state, log);

    public void OnEnter() => Log.Add($"{State}:enter");
    public void OnExit() => Log.Add($"{State}:exit");
    public void OnUpdate() => Log.Add($"{State}:update");
    public void OnLateUpdate()
    {
    }

    public void OnFixedUpdate()
    {
    }
}

// ---- 条件系统测试 ----

public class ConditionTests
{
    private static (Architecture arch, FlowTestDomain domain) NewArch()
    {
        var arch = new Architecture();
        var domain = new FlowTestDomain();
        arch.RegisterData(domain);
        return (arch, domain);
    }

    [Fact]
    public void BindableProperty_Int_CompareAndLiveUpdate()
    {
        var (arch, domain) = NewArch();
        var condition = new Condition("FlowTestDomain.Count", CompareOp.GreaterEqual, 10);

        Assert.False(condition.IsMet(arch)); // Count=0

        domain.Count.Value = 10; // 数据一变
        Assert.True(condition.IsMet(arch)); // 下次轮询立即可见（无需重建绑定）
    }

    [Fact]
    public void AllOps_Semantics()
    {
        var (arch, domain) = NewArch();
        domain.Ratio.Value = 0.5f;

        Assert.True(new Condition("FlowTestDomain.Ratio", CompareOp.GreaterEqual, 0.5f).IsMet(arch));
        Assert.True(new Condition("FlowTestDomain.Ratio", CompareOp.Greater, 0.4f).IsMet(arch));
        Assert.True(new Condition("FlowTestDomain.Ratio", CompareOp.Equal, 0.5f).IsMet(arch));
        Assert.True(new Condition("FlowTestDomain.Ratio", CompareOp.Less, 0.6f).IsMet(arch));
        Assert.True(new Condition("FlowTestDomain.Ratio", CompareOp.LessEqual, 0.5f).IsMet(arch));
        Assert.True(new Condition("FlowTestDomain.Ratio", CompareOp.NotEqual, 0.7f).IsMet(arch));

        Assert.False(new Condition("FlowTestDomain.Ratio", CompareOp.Equal, 0.7f).IsMet(arch));
    }

    [Fact]
    public void Bool_NormalizesTo01()
    {
        var (arch, domain) = NewArch();

        Assert.False(new Condition("FlowTestDomain.Flag", CompareOp.Equal, 1f).IsMet(arch));
        domain.Flag.Value = true;
        Assert.True(new Condition("FlowTestDomain.Flag", CompareOp.Equal, 1f).IsMet(arch));
    }

    [Fact]
    public void PlainNumericField_Polled()
    {
        var (arch, domain) = NewArch();

        Assert.True(new Condition("FlowTestDomain.PlainField", CompareOp.Equal, 3f).IsMet(arch));
        domain.PlainField = 5;
        Assert.True(new Condition("FlowTestDomain.PlainField", CompareOp.Equal, 5f).IsMet(arch));
    }

    [Fact]
    public void ReferenceCompare_DataAgainstData()
    {
        var (arch, domain) = NewArch();
        domain.Count.Value = 3;
        domain.Ratio.Value = 3f; // 两条数据相等

        var condition = new Condition("FlowTestDomain.Count", CompareOp.Equal, 0)
        {
            UseReference = true,
            ReferencePath = "FlowTestDomain.Ratio",
        };

        Assert.True(condition.IsMet(arch)); // Count == Ratio

        domain.Ratio.Value = 4f;
        Assert.False(condition.IsMet(arch));
    }

    [Fact]
    public void IndexerStar_RedirectsToSubModel()
    {
        var (arch, domain) = NewArch();
        var sub = (FlowSubModel)domain.GetSubModel("player1")!;
        sub.SubCount.Value = 7;

        var condition = new Condition("FlowTestDomain*.SubCount", CompareOp.Equal, 7f)
        {
            UseIndex = true,
            Index = "player1",
        };

        Assert.True(condition.IsMet(arch));

        sub.SubCount.Value = 8;
        Assert.False(condition.IsMet(arch));
    }

    [Fact]
    public void UnresolvableTypeOrMember_IsMetFalseWithLog()
    {
        var errors = new List<string>();
        KorloLog.ErrorSink = m => errors.Add(m);
        try
        {
            var (arch, _) = NewArch();

            Assert.False(new Condition("NoSuchType.Count", CompareOp.Equal, 1f).IsMet(arch));
            Assert.False(new Condition("FlowTestDomain.NoSuchMember", CompareOp.Equal, 1f).IsMet(arch));
            Assert.Equal(2, errors.Count);
        }
        finally
        {
            KorloLog.ErrorSink = m => Console.WriteLine(m);
        }
    }
}

// ---- 流程线测试 ----

public class FlowLineTests
{
    private static (Architecture arch, FlowTestDomain domain) NewArch()
    {
        var arch = new Architecture();
        var domain = new FlowTestDomain();
        arch.RegisterData(domain);
        return (arch, domain);
    }

    [Fact]
    public void Build_EntersInitialState_WithEnterExitOrder()
    {
        var log = new List<string>();
        var line = new FlowLineBase<TestFlowState>(TestFlowState.Idle);
        line.Build(new[]
        {
            new TestFlowStateNode(TestFlowState.Idle, log),
            new TestFlowStateNode(TestFlowState.Running, log),
        }, architecture: null);

        Assert.Equal(TestFlowState.Idle, line.CurrentState);
        Assert.Equal(new[] { "Idle:enter" }, log); // 初始态进入，无前态 Exit
    }

    [Fact]
    public void ManualChangeFlow_ExitsOldBeforeEnterNew()
    {
        var log = new List<string>();
        var line = new FlowLineBase<TestFlowState>(TestFlowState.Idle);
        line.Build(new[]
        {
            new TestFlowStateNode(TestFlowState.Idle, log),
            new TestFlowStateNode(TestFlowState.Running, log),
        }, architecture: null);

        line.ChangeFlow(TestFlowState.Running);

        Assert.Equal(new[] { "Idle:enter", "Idle:exit", "Running:enter" }, log);
    }

    [Fact]
    public void DataCondition_TransitionsNextFrameAfterChange()
    {
        // 方法论核心断言：数据一变，下一次 Update 即转换（每帧轮询 + 直绑 getter）
        var (arch, domain) = NewArch();
        var log = new List<string>();
        var idle = new TestFlowStateNode(TestFlowState.Idle, log)
        {
            Transitions = new[]
            {
                new FlowTransition<TestFlowState>(TestFlowState.Running,
                    new Condition("FlowTestDomain.Count", CompareOp.GreaterEqual, 5)),
            },
        };

        var line = new FlowLineBase<TestFlowState>(TestFlowState.Idle);
        line.Build(new IFlowState<TestFlowState>[] { idle, new TestFlowStateNode(TestFlowState.Running, log) }, arch);
        log.Clear();

        line.Update(); // Count=0：不满足，停留（回调 Idle:update）
        Assert.Equal(TestFlowState.Idle, line.CurrentState);

        domain.Count.Value = 5; // 数据变
        line.Update(); // 下一帧即转
        Assert.Equal(TestFlowState.Running, line.CurrentState);
        Assert.Equal(new[] { "Idle:update", "Idle:exit", "Running:enter" }, log);
    }

    [Fact]
    public void CodeCondition_AndMergedWithDataCondition()
    {
        var (arch, domain) = NewArch();
        var log = new List<string>();
        var gate = false;
        var idle = new TestFlowStateNode(TestFlowState.Idle, log)
        {
            Transitions = new[]
            {
                new FlowTransition<TestFlowState>(TestFlowState.Done,
                    new Condition("FlowTestDomain.Count", CompareOp.GreaterEqual, 5)),
            },
            TransitionConditions = new Func<TestFlowState, TestFlowState, bool>[]
            {
                (_, _) => gate, // 代码条件未放行
            },
        };

        var line = new FlowLineBase<TestFlowState>(TestFlowState.Idle);
        line.Build(new IFlowState<TestFlowState>[] { idle, new TestFlowStateNode(TestFlowState.Done, log) }, arch);

        domain.Count.Value = 10; // 数据满足
        line.Update();
        Assert.Equal(TestFlowState.Idle, line.CurrentState); // 代码条件 AND 拦住

        gate = true; // 代码放行
        line.Update();
        Assert.Equal(TestFlowState.Done, line.CurrentState);
    }

    [Fact]
    public void NoTransitionsConfigured_StaysUntilManual()
    {
        var log = new List<string>();
        var line = new FlowLineBase<TestFlowState>(TestFlowState.Idle);
        line.Build(new[] { new TestFlowStateNode(TestFlowState.Idle, log) }, architecture: null);

        for (var i = 0; i < 10; i++)
            line.Update();

        Assert.Equal(TestFlowState.Idle, line.CurrentState); // 不自动转换
        line.ChangeFlow(TestFlowState.Done); // 手动
        Assert.Equal(TestFlowState.Done, line.CurrentState);
    }

    [Fact]
    public void ActorLine_ActorAsMachineContext()
    {
        var log = new List<string>();
        var actor = new TestGun();
        var line = new FlowLineBase<TestFlowState, TestGun>(TestFlowState.Idle)
        {
            Actor = actor,
        };
        line.Build(new[]
        {
            new TestFlowStateNode(TestFlowState.Idle, log),
            new TestFlowStateNode(TestFlowState.Running, log),
        }, architecture: null);

        line.ChangeFlow(TestFlowState.Running);

        Assert.Same(actor, line.Actor);
        Assert.Equal(TestFlowState.Running, line.CurrentState);
    }

    private class TestGun
    {
    }
}
