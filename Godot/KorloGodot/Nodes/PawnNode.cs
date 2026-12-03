using Godot;
using Korlo.Core;

namespace Korlo.GodotGame;

/// <summary>
/// 池化节点契约：任何节点形态（Node/Node2D/Node3D…）实现即可进对象池
/// （PawnModuleNode 的注册/租借/回收按本接口操作）。
/// </summary>
public interface IPawnNode : IPooled
{
    /// <summary>每次出场的反馈与订阅所有者。</summary>
    PawnLifetime Lifetime { get; }
    /// <summary>激活前恢复本次数据。</summary>
    void PrepareSpawn();
    /// <summary>从池中租出时触发（进程与可见性已恢复）。</summary>
    void OnSpawn();

    /// <summary>归还池前触发。</summary>
    void OnDespawn();

    /// <summary>池激活状态应用（视觉形态重写为 Visible 赋值）。</summary>
    void ApplyPoolActive(bool active);
}

/// <summary>
/// 池化对象节点基类（对应 Unity 版 Pawn）。
/// 池模块（PawnModuleNode）管理其节点树挂载、进程启停与销毁；
/// 子类按需重写 <see cref="ApplyPoolActive"/> 处理视觉可见性（Node2D/Node3D 子类设置 Visible）。
/// </summary>
[GlobalClass]
public partial class PawnNode : Node, IPawnNode, IController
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

    /// <summary>池回收键（池模块租借时写入，回收时据此定位池）。</summary>
    public Type? PoolType { get; set; }

    /// <summary>注册名键（分组随机命中时为实际变体名）。</summary>
    public string PoolName { get; set; } = string.Empty;

    /// <summary>从池中租出时触发（进程已恢复；可见性经 ApplyPoolActive(true)）。</summary>
    public virtual void OnSpawn()
    {
    }

    /// <summary>归还池前触发（之后进程停用 + ApplyPoolActive(false)）。</summary>
    public virtual void OnDespawn()
    {
    }

    /// <summary>
    /// 池激活状态应用（默认空——纯逻辑节点无可见性概念；
    /// 视觉节点子类重写为 Visible 赋值，等价 Unity 的 SetActive 可见性部分）。
    /// </summary>
    public virtual void ApplyPoolActive(bool active)
    {
    }
}
