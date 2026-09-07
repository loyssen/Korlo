using Godot;
using Korlo.Core;

namespace Korlo.Adapter;

/// <summary>
/// 特效节点基类（对应 Unity 版 Effect）：经对象池租借（PawnModuleNode 注册工厂，
/// 池实例挂池模块子树），可直接 Play 或经 <see cref="ViewModuleNode.EnqueueEffect"/>
/// 排队按序播放；播完经 <see cref="Recycle"/> 回池。子类在 Play 启动演出并驱动 IsEffectEnded。
/// </summary>
public partial class EffectNode : PawnNode2D, IQueuedEffect
{
    /// <summary>演出是否已播完（子类播放逻辑置位）。</summary>
    public virtual bool IsEffectEnded { get; protected set; }

    /// <summary>资源就绪可播（默认立即就绪）。</summary>
    public virtual bool IsEffectReady => true;

    public virtual void Play()
    {
    }

    public void SetActive(bool active)
    {
        Visible = active;
        ProcessMode = active ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
    }

    /// <summary>播完回池（父节点即池模块——池工厂挂载；由子类演出结束时调用）。</summary>
    public void Recycle()
    {
        IsEffectEnded = false;
        (GetParent() as PawnModuleNode)?.Despawn(this);
    }
}
