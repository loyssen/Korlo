using Godot;
using Korlo.Core;

namespace Korlo.GodotGame;

/// <summary>流程线节点基类（非泛型锚点：流程模块按此收集；泛型形态见 FlowLineNode）。 </summary>
public abstract partial class FlowLineNodeBase : Node
{
    /// <summary>所属架构（初始化时由流程模块注入；状态节点经此取数据/发命令）。</summary>
    public IArchitecture? Architecture { get; internal set; }

    /// <summary>由流程模块在初始化时调用：绑定架构、收集状态并构建状态机。</summary>
    internal abstract void InitializeLine(IArchitecture architecture);
}

/// <summary>
/// 无主体流程线节点（对应 Unity 版 FlowLine&lt;TState&gt;）：收集子级
/// <see cref="FlowStateNode{TState}"/>（跳过嵌套流程线子树）构建状态机，
/// 经 <see cref="_Process"/> 自驱动（先查转换再回调当前状态——数据一变下一帧即转）。
/// 转换双轨制与数据条件语义见框架设计文档 §9.3。泛型类不可挂场景——游戏层用具体子类。
/// </summary>
public partial class FlowLineNode<TState> : FlowLineNodeBase, ILateUpdate where TState : struct, Enum
{
    public TState InitialState { get; set; }

    protected FlowLineBase<TState> Line = null!;

    public TState CurrentState => Line.CurrentState;

    /// <summary>手动转换（转换双轨制之代码轨）。</summary>
    public void ChangeFlow(TState targetState) => Line.ChangeFlow(targetState);

    internal override void InitializeLine(IArchitecture architecture)
    {
        Architecture = architecture;
        var states = new List<FlowStateNode<TState>>();
        CollectChildStates(this, states);

        Line = new FlowLineBase<TState>(InitialState);
        foreach (var state in states)
            state.LineBase = this;
        Line.Build(states, architecture);
        this.RegisterTick(); // 后期通道（分发节点清场时统一注销）

        KorloLog.Info($"[Flow] {GetType().Name} 构建完成（{states.Count} 状态），进入初始态 {Line.CurrentState}");
    }

    public override void _Process(double delta) => Line?.Update();

    public override void _PhysicsProcess(double delta) => Line?.FixedUpdate();

    /// <summary>后期驱动经 UpdateDispatcher（Godot 无 _LateProcess；场景无分发节点时静默跳过）。</summary>
    public void OnLateUpdate(double delta) => Line?.LateUpdate();

    private static void CollectChildStates(Node node, List<FlowStateNode<TState>> sink)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is FlowLineNodeBase)
                continue; // 嵌套流程线子树归嵌套线所有

            if (child is FlowStateNode<TState> stateNode)
                sink.Add(stateNode);

            CollectChildStates(child, sink);
        }
    }
}
