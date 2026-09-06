using Godot;
using Korlo.Core;

namespace Korlo.Adapter;

/// <summary>
/// 流程状态节点（对应 Unity 版 Flow）：挂在流程线子树下，代表流程的一个阶段。
/// 状态值可 [Export] 编辑器配置（或代码在场景外装配时赋值）；
/// 转换声明（数据条件/代码条件）以代码重写属性（Inspector 条件编辑器后续以 EditorPlugin 提供）。
/// 状态语义由具体游戏决定（§9.3 方法论）。泛型类不可挂场景——游戏层用具体子类。
/// </summary>
public partial class FlowStateNode<TState> : Node, IFlowState<TState> where TState : struct, Enum
{
    public TState State { get; set; }

    /// <summary>所属流程线（构建时由流程线回填；<see cref="GetLine{TLine}"/> 取具体类型）。</summary>
    internal FlowLineNodeBase? LineBase { get; set; }

    /// <summary>转出转换定义（数据条件组；null/空 = 不自动转出，须手动 ChangeFlow）。</summary>
    public virtual FlowTransition<TState>[]? Transitions => null;

    /// <summary>代码条件（与 Transitions 同下标 AND 合并）。</summary>
    public virtual Func<TState, TState, bool>[]? TransitionConditions => null;

    /// <summary>取所属流程线的具体类型（状态内访问主体/架构入口）。</summary>
    protected TLine? GetLine<TLine>() where TLine : FlowLineNodeBase => LineBase as TLine;

    public virtual void OnEnter()
    {
    }

    public virtual void OnExit()
    {
    }

    public virtual void OnUpdate()
    {
    }

    public virtual void OnLateUpdate()
    {
    }

    public virtual void OnFixedUpdate()
    {
    }
}
