using System.Numerics;
using Korlo.Core;

namespace KorloCore.Tests;

public class MovementTests
{
    private static MovementContext NewContext(float speed = 100f, float maxX = 500f)
    {
        var ctx = new MovementContext
        {
            Position = Vector2.Zero,
            Direction = Vector2.UnitX,
            Speed = speed,
            BoundsMin = new Vector2(-50f, -50f),
            BoundsMax = new Vector2(maxX, 50f),
        };
        return ctx;
    }

    [Fact]
    public void LinearMove_DisplacesBySpeedTimesDelta()
    {
        var strategy = new LinearMove();
        var ctx = NewContext(speed: 100f);
        strategy.OnEnter(ctx);

        strategy.Tick(ctx, 0.5); // 100 × 0.5 = 50

        Assert.Equal(50f, ctx.Position.X);
        Assert.False(strategy.IsCompleted(ctx));
        strategy.OnExit(ctx);
    }

    [Fact]
    public void OutOfBounds_Detected()
    {
        var ctx = NewContext(maxX: 100f);
        ctx.Position = new Vector2(101f, 0f);

        Assert.True(ctx.OutOfBounds);
    }

    [Fact]
    public void MoverCore_TicksAndFiresCompletedOnBoundary()
    {
        var mover = new MoverCore();
        var ctx = mover.Context;
        ctx.Position = Vector2.Zero;
        ctx.Direction = Vector2.UnitX;
        ctx.Speed = 1000f;
        ctx.BoundsMax = new Vector2(100f, 100f);

        IMoveStrategy? completedBy = null;
        mover.Completed += s => completedBy = s;
        mover.SetStrategy(new LinearMove());

        mover.Tick(0.05); // 50：域内
        Assert.Null(completedBy);

        mover.Tick(0.1); // +100 = 150：出界
        Assert.NotNull(completedBy);
        Assert.IsType<LinearMove>(completedBy);
        Assert.Null(mover.Strategy); // 完成后卸下（宿主决定下一步）
    }

    [Fact]
    public void MoverCore_SetStrategy_ExitsOldEntersNew()
    {
        var mover = new MoverCore();
        var log = new List<string>();
        var first = new TrackedStrategy("first", log);
        var second = new TrackedStrategy("second", log);

        mover.SetStrategy(first);
        mover.SetStrategy(second);

        Assert.Equal(new[] { "first:enter", "first:exit", "second:enter" }, log);
        Assert.Same(second, mover.Strategy);
    }

    [Fact]
    public void MoverCore_NoStrategy_TickIsSafe()
    {
        var mover = new MoverCore();
        mover.Tick(1.0); // 不抛
    }

    private sealed class TrackedStrategy : IMoveStrategy
    {
        private readonly string _name;
        private readonly List<string> _log;

        public TrackedStrategy(string name, List<string> log) => (_name, _log) = (name, log);

        public void OnEnter(MovementContext context) => _log.Add($"{_name}:enter");
        public void Tick(MovementContext context, double delta) { }
        public void OnExit(MovementContext context) => _log.Add($"{_name}:exit");
        public bool IsCompleted(MovementContext context) => false;
    }
}

public class MoverCoreControlTests
{
    private class ProbeStrategy : IMoveStrategy
    {
        public double LastDelta;
        public int Ticks;

        public void OnEnter(MovementContext context) { }
        public void Tick(MovementContext context, double delta)
        {
            LastDelta = delta;
            Ticks++;
        }
        public void OnExit(MovementContext context) { }
        public bool IsCompleted(MovementContext context) => false;
    }

    private sealed class ProbeStrategyB : ProbeStrategy { }

    [Fact]
    public void SpeedScale_ScalesTickTime()
    {
        var mover = new MoverCore { SpeedScale = 0.5f };
        var probe = new ProbeStrategy();
        mover.SetStrategy(probe);

        mover.Tick(1.0);

        Assert.Equal(0.5, probe.LastDelta, 3);
    }

    [Fact]
    public void Gates_BlockTick_StrategyKept()
    {
        var mover = new MoverCore();
        var probe = new ProbeStrategy();
        mover.SetStrategy(probe);

        mover.MoveEnabled = false;
        mover.Tick(1.0);
        mover.MoveEnabled = true;
        mover.TickEnabled = false; // 群控关
        mover.Tick(1.0);

        Assert.Equal(0, probe.Ticks);
        Assert.Same(probe, mover.Strategy); // 门只挂起不卸策略
    }

    [Fact]
    public void Registry_DefaultFirst_Explicit_Random()
    {
        var mover = new MoverCore();
        var a = new ProbeStrategy();
        var b = new ProbeStrategyB();
        mover.AddStrategy(a);
        mover.AddStrategy(b);

        mover.ApplyDefaultStrategy();
        Assert.Same(a, mover.Strategy); // 无默认指定 → 注册表首个

        mover.DefaultStrategyType = typeof(ProbeStrategyB);
        mover.ApplyDefaultStrategy();
        Assert.Same(b, mover.Strategy);
    }

    [Fact]
    public void SetStrategyT_FromRegistry()
    {
        var mover = new MoverCore();
        var b = new ProbeStrategyB();
        mover.AddStrategy(b);

        mover.SetStrategy<ProbeStrategyB>();

        Assert.Same(b, mover.Strategy);
    }

    [Fact]
    public void StopStrategy_ExitsButKeepsRegistry()
    {
        var mover = new MoverCore();
        var a = new ProbeStrategy();
        mover.AddStrategy(a);
        mover.SetStrategy<ProbeStrategy>();

        mover.StopStrategy();

        Assert.Null(mover.Strategy);
        mover.ApplyDefaultStrategy(); // 注册表还在，可再启用
        Assert.Same(a, mover.Strategy);
    }
}

public class WaypointsMoveTests
{
    [Fact]
    public void FollowsPointsInOrder_CompletesAtEnd()
    {
        var waypoints = new[]
        {
            new System.Numerics.Vector2(10f, 0f),
            new System.Numerics.Vector2(10f, 10f),
            new System.Numerics.Vector2(20f, 10f),
        };
        var strategy = new WaypointsMove(waypoints);
        var ctx = new MovementContext
        {
            Position = System.Numerics.Vector2.Zero,
            Speed = 100f,
            BoundsMin = new System.Numerics.Vector2(-1000f),
            BoundsMax = new System.Numerics.Vector2(1000f),
        };
        strategy.OnEnter(ctx);

        for (var i = 0; i < 600 && !strategy.IsCompleted(ctx); i++)
            strategy.Tick(ctx, 1.0 / 60);

        Assert.True(strategy.IsCompleted(ctx));
        // 末段按容差判定到达：终点 4 单位内即完成
        Assert.InRange(ctx.Position.X, 16f, 20f);
        Assert.InRange(ctx.Position.Y, 6f, 10f);
    }

    [Fact]
    public void FacesSegmentDirection()
    {
        var strategy = new WaypointsMove(new[] { new System.Numerics.Vector2(0f, 50f) });
        var ctx = new MovementContext { Speed = 10f };
        strategy.OnEnter(ctx);

        strategy.Tick(ctx, 1.0);

        Assert.Equal(0f, ctx.Facing.X, 3); // 朝正上
        Assert.Equal(1f, ctx.Facing.Y, 3);
    }
}

public class FacingTests
{
    [Fact]
    public void FaceDirection_NormalizesAndIgnoresTiny()
    {
        var ctx = new MovementContext();
        ctx.FaceDirection(new System.Numerics.Vector2(0f, 5f));
        Assert.Equal(1f, ctx.Facing.Y, 3);

        ctx.FaceDirection(System.Numerics.Vector2.Zero); // 微小忽略
        Assert.Equal(1f, ctx.Facing.Y, 3);
    }
}
