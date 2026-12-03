using System.Numerics;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Linq;

namespace Korlo.Core
{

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

        /// <summary>当前朝向（单位向量；策略经 <see cref="FaceDirection"/> 写入，适配层同步引擎节点旋转）。</summary>
        public Vector2 Facing = Vector2.UnitX;

        /// <summary>设置朝向（微小向量忽略）。</summary>
        public void FaceDirection(Vector2 direction)
        {
            if (direction.LengthSquared() < 1e-4f) return;
            Facing = Vector2.Normalize(direction);
        }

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

    /// <summary>直线移动：方向与速度恒定，出活动域即完成（无实例状态，可跨角色共享）。</summary>
    public sealed class LinearMove : IMoveStrategy
    {
        public void OnEnter(MovementContext context) => context.FaceDirection(context.Direction);

        public void Tick(MovementContext context, double delta) =>
            context.Position += context.Direction * (context.Speed * (float)delta);

        public void OnExit(MovementContext context)
        {
        }

        public bool IsCompleted(MovementContext context) => context.OutOfBounds;
    }

    /// <summary>
    /// 移动驱动器（角色移动核心）：持有上下文与当前策略，逐帧 Tick（乘速度倍率）并在策略
    /// 完成时触发 <see cref="Completed"/>（回收/轮换由宿主订阅处理——如出界回池）。
    /// 策略注册表支持多策略角色：注册一批策略后 <see cref="ApplyDefaultStrategy"/> 按默认/随机选用
    /// （策略实例可跨生成复用——池化角色免每次生成 new 策略）。
    /// </summary>
    public sealed class MoverCore
    {
        // 与上游 Random.Shared 等价：每线程一个实例，避免共享 Random 的竞态。
        [ThreadStatic] private static Random? _rng;
        private static Random Rng => _rng ??= new Random();

        private readonly Dictionary<Type, IMoveStrategy> _strategies = new();

        public MovementContext Context { get; } = new();

        /// <summary>当前策略完成（出界等）时触发，参数为完成的策略。</summary>
        public event Action<IMoveStrategy>? Completed;

        public IMoveStrategy? Strategy { get; private set; }

        /// <summary>速度倍率（全局缩放，如减速类状态效果；策略 Tick 收到缩放后的时间）。</summary>
        public float SpeedScale { get; set; } = 1f;

        /// <summary>是否允许移动（角色状态回调控制；false 挂起当前策略不退出）。</summary>
        public bool MoveEnabled { get; set; } = true;

        /// <summary>是否参与逐帧驱动（群控开关：编队/群体托管时禁用个体独立驱动）。</summary>
        public bool TickEnabled { get; set; } = true;

        /// <summary>默认策略类型（ApplyDefaultStrategy 选用；null = 注册表首个）。</summary>
        public Type? DefaultStrategyType { get; set; }

        /// <summary>生成时从注册表随机选策略（忽略默认指定）。</summary>
        public bool RandomStrategyOnSpawn { get; set; }

        // ── 策略注册表 ──

        /// <summary>注册策略（以运行时类型为键，后注册覆盖）。</summary>
        public void AddStrategy(IMoveStrategy strategy) => _strategies[strategy.GetType()] = strategy;

        public T? GetStrategy<T>() where T : class, IMoveStrategy =>
            _strategies.GetValueOrDefault(typeof(T)) as T;

        /// <summary>切换到注册表中的指定策略类型。</summary>
        public void SetStrategy<T>() where T : IMoveStrategy
        {
            if (_strategies.GetValueOrDefault(typeof(T)) is { } s)
                SetStrategy(s);
        }

        /// <summary>按默认/随机选用注册表策略（生成时调用；注册表空则不动）。</summary>
        public void ApplyDefaultStrategy()
        {
            if (_strategies.Count == 0) return;
            if (RandomStrategyOnSpawn)
            {
                SetStrategy(_strategies.Values.ElementAt(Rng.Next(_strategies.Count)));
                return;
            }
            if (DefaultStrategyType != null && _strategies.TryGetValue(DefaultStrategyType, out var s))
            {
                SetStrategy(s);
                return;
            }
            SetStrategy(_strategies.Values.First());
        }

        /// <summary>切换策略（旧策略 OnExit → 新策略 OnEnter）。</summary>
        public void SetStrategy(IMoveStrategy strategy)
        {
            Strategy?.OnExit(Context);
            Strategy = strategy;
            strategy.OnEnter(Context);
        }

        /// <summary>停用当前策略（OnExit 并清空；注册表保留）。</summary>
        public void StopStrategy()
        {
            Strategy?.OnExit(Context);
            Strategy = null;
        }

        /// <summary>逐帧驱动：门检查 → Tick 当前策略（时间乘速度倍率），完成时触发 Completed。</summary>
        public void Tick(double delta)
        {
            if (!MoveEnabled || !TickEnabled || Strategy == null) return;

            Strategy.Tick(Context, delta * SpeedScale);
            if (Strategy.IsCompleted(Context))
            {
                var completed = Strategy;
                Strategy = null;
                completed.OnExit(Context);
                Completed?.Invoke(completed);
            }
        }
    }

    /// <summary>
    /// 路点移动：按序走向路点列表，每段朝向目标；走完即完成（路点为绝对坐标，
    /// 生成方按出生点构造）。到达判定按距离容差。
    /// </summary>
    public sealed class WaypointsMove : IMoveStrategy
    {
        private readonly IReadOnlyList<Vector2> _waypoints;
        private readonly float _tolerance;
        private int _index;

        public WaypointsMove(IReadOnlyList<Vector2> waypoints, float tolerance = 4f)
        {
            if (waypoints.Count == 0) throw new ArgumentException("路点列表不能为空", nameof(waypoints));
            _waypoints = waypoints;
            _tolerance = tolerance;
        }

        public void OnEnter(MovementContext context) => _index = 0;

        public void Tick(MovementContext context, double delta)
        {
            if (IsCompleted(context)) return;

            var target = _waypoints[_index];
            var offset = target - context.Position;
            var distance = offset.Length();
            if (distance <= _tolerance)
            {
                _index++;
                return;
            }

            var direction = offset / distance;
            context.FaceDirection(direction);
            var step = MathF.Min(context.Speed * (float)delta, distance);
            context.Position += direction * step;
        }

        public void OnExit(MovementContext context) { }

        public bool IsCompleted(MovementContext context) => _index >= _waypoints.Count;
    }
}
