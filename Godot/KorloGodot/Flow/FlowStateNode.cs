using Godot;
using Korlo.Core;

namespace Korlo.GodotGame;

/// <summary>
/// 流程状态节点（对应 Unity 版 Flow）：挂在流程线子树下，代表流程的一个阶段。
/// 转换声明经代码 override <see cref="Transitions"/>（数据条件组 + 代码条件同下标 AND）。
/// Inspector 结构化配置经探针实证不可达（源生成器限制 [Export] 声明位置须基类链
/// 全引擎原生——状态节点必经自定义泛型基类），故转换一律纯代码。
/// 状态语义由具体游戏决定（§8.3 方法论）。泛型类不可挂场景——游戏层用具体子类。
/// </summary>
public partial class FlowStateNode<TState> : Node, IFlowState<TState> where TState : struct, Enum
{
    public TState State { get; set; }

    /// <summary>所属流程线（构建时由流程线回填；<see cref="GetLine{TLine}"/> 取具体类型）。</summary>
    internal FlowLineNodeBase? LineBase { get; set; }

    /// <summary>
    /// 转出转换定义（数据条件组；null/空 = 不自动转出，须手动 ChangeFlow）。
    /// 子类 override 声明（纯代码轨）。
    /// </summary>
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
