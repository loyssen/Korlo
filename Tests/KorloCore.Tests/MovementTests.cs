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
