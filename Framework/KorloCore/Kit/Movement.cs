using System.Numerics;

namespace Korlo.Core;

/// <summary>
/// 移动上下文——移动策略读写的唯一通道（引擎无关，坐标为纯数值；
/// 适配层负责与引擎坐标互转）。语义对应 Unity 版 MovementContext（精简）。
/// </summary>
public sealed class MovementContext
{
    /// <summary>当前位置。</summary>
    public Vector2 Position;

    /// <summary>移动方向（单位向量）。</summary>
    public Vector2 Direction = Vector2.UnitX;

    /// <summary>速度（单位/秒）。</summary>
    public float Speed;

    /// <summary>活动域下界（位置越出 [BoundsMin, BoundsMax] 即视为完成/出界）。</summary>
    public Vector2 BoundsMin;

    /// <summary>活动域上界。</summary>
    public Vector2 BoundsMax;

    /// <summary>位置是否已出活动域。</summary>
    public bool OutOfBounds =>
        Position.X < BoundsMin.X || Position.X > BoundsMax.X ||
        Position.Y < BoundsMin.Y || Position.Y > BoundsMax.Y;
}

/// <summary>移动策略：OnEnter → 每帧 Tick → 完成/切换时 OnExit（对应 Unity 版 MoveStrategy 契约）。</summary>
public interface IMoveStrategy
{
    void OnEnter(MovementContext context);

    void Tick(MovementContext context, double delta);

    void OnExit(MovementContext context);

    bool IsCompleted(MovementContext context);
}

/// <summary>直线移动：方向与速度恒定，出活动域即完成。</summary>
public sealed class LinearMove : IMoveStrategy
{
    public void OnEnter(MovementContext context)
    {
    }

    public void Tick(MovementContext context, double delta) =>
        context.Position += context.Direction * (context.Speed * (float)delta);

    public void OnExit(MovementContext context)
    {
    }

    public bool IsCompleted(MovementContext context) => context.OutOfBounds;
}

/// <summary>
/// 移动驱动器：持有上下文与当前策略，逐帧 Tick 并在策略完成时触发 <see cref="Completed"/>
/// （策略自动轮换/回收由宿主订阅 Completed 处理——如出界回池）。
/// 完整 Character 形态（状态机 + 多策略扫描）后续按 Unity 版移植，本核先行。
/// </summary>
public sealed class MoverCore
{
    public MovementContext Context { get; } = new();

    /// <summary>当前策略完成（出界等）时触发，参数为完成的策略。</summary>
    public event Action<IMoveStrategy>? Completed;

    public IMoveStrategy? Strategy { get; private set; }

    /// <summary>切换策略（旧策略 OnExit → 新策略 OnEnter）。</summary>
    public void SetStrategy(IMoveStrategy strategy)
    {
        Strategy?.OnExit(Context);
        Strategy = strategy;
        strategy.OnEnter(Context);
    }

    /// <summary>逐帧驱动：Tick 当前策略，完成时触发 Completed（策略保持，宿主决定切换/回收）。</summary>
    public void Tick(double delta)
    {
        if (Strategy == null) return;

        Strategy.Tick(Context, delta);
        if (Strategy.IsCompleted(Context))
        {
            var completed = Strategy;
            Strategy = null;
            completed.OnExit(Context);
            Completed?.Invoke(completed);
        }
    }
}
