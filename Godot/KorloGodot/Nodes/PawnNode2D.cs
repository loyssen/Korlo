using Godot;
using Korlo.GodotGame;
using Korlo.Core;

namespace Korlo.GodotGame;

/// <summary>
/// 2D 视觉池化节点：ApplyPoolActive 联动 Visible（池内休眠 = 隐藏 + 停进程，
/// 等价 Unity SetActive）。移动由 <see cref="MoverCore"/> 驱动（引擎无关坐标，此处同步）。
/// </summary>
public partial class PawnNode2D : Node2D, IPawnNode, IController
{
    /// <summary>本实体的出场周期；延迟反馈必须校验捕获的代次。</summary>
    public PawnLifetime Lifetime { get; } = new();

    /// <summary>单游戏架构访问点。</summary>
    public IArchitecture GetArchitecture() => Architecture.Interface
        ?? throw new InvalidOperationException("实体所在游戏尚未完成架构装配。");

    /// <summary>出场前准备（恢复数据）；先于激活和 OnSpawn。</summary>
    public virtual void PrepareSpawn() { }

    /// <summary>离树时取消未完成反馈及本次订阅。</summary>
    public override void _ExitTree() => Lifetime.End();

    /// <summary>池回收键（池模块租借时写入）。</summary>
    public Type? PoolType { get; set; }

    /// <summary>注册名键（分组随机命中时为实际变体名）。</summary>
    public string PoolName { get; set; } = string.Empty;

    /// <summary>移动驱动器（引擎无关；_Process 同步到节点坐标；生成方装配策略）。</summary>
    public MoverCore Mover { get; } = new();

    private System.Numerics.Vector2 _syncedFacing;

    public override void _Process(double delta)
    {
        Mover.Tick(delta);
        Position = new Vector2(Mover.Context.Position.X, Mover.Context.Position.Y);

        // 朝向同步：策略经 Context.FaceDirection 写入（变更才更新——免每帧设置旋转）
        if (Mover.Context.Facing != _syncedFacing)
        {
            _syncedFacing = Mover.Context.Facing;
            Rotation = MathF.Atan2(_syncedFacing.Y, _syncedFacing.X);
        }
    }

    public virtual void OnSpawn()
    {
    }

    public virtual void OnDespawn()
    {
    }

    /// <summary>池激活状态：进程由池模块管理，此处联动可见性。</summary>
    public virtual void ApplyPoolActive(bool active) => Visible = active;
}
