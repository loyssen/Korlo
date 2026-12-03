using Godot;
using Korlo.Core;

namespace Korlo.GodotGame;

/// <summary>
/// 带玩法主体的流程线节点（对应 Unity 版 FlowLine&lt;TState, TActor&gt;；主动玩法的核心形态）：
/// 状态机以 <see cref="Actor"/> 为上下文——玩家化身或子玩法焦点（子流程可换主体，见 §9.3）。
/// 主体解析：ActorPath 指定（缺省时自动搜索子树第一个 TActor 节点）。
/// </summary>
public partial class FlowLineNode<TState, TActor> : FlowLineNodeBase, ILateUpdate
    where TState : struct, Enum where TActor : Node
{
    public TState InitialState { get; set; }

    /// <summary>玩法主体节点路径（空 = 自动搜索子树第一个 TActor）。</summary>
    [Export] public NodePath? ActorPath { get; set; }

    protected FlowLineBase<TState, TActor> Line = null!;

    /// <summary>玩法主体（构建后可用）。</summary>
    public TActor? Actor => Line?.Actor;

    public TState CurrentState => Line.CurrentState;

    /// <summary>手动转换。</summary>
    public void ChangeFlow(TState targetState) => Line.ChangeFlow(targetState);

    internal override void InitializeLine(IArchitecture architecture)
    {
        Architecture = architecture;
        var actor = ResolveActor();

        var states = new List<FlowStateNode<TState>>();
        CollectChildStates(this, states);

        Line = new FlowLineBase<TState, TActor>(InitialState) { Actor = actor };
        foreach (var state in states)
            state.LineBase = this;
        Line.Build(states, architecture);

        this.RegisterTick(); // 后期通道（分发节点清场时统一注销）
        KorloLog.Info($"[Flow] {GetType().Name} 构建完成（{states.Count} 状态，主体 {actor?.Name ?? "无"}），"
                      + $"进入初始态 {Line.CurrentState}");
    }

    public override void _Process(double delta) => Line?.Update();

    public override void _PhysicsProcess(double delta) => Line?.FixedUpdate();

    /// <summary>后期驱动经 UpdateDispatcher（Godot 无 _LateProcess；场景无分发节点时静默跳过）。</summary>
    public void OnLateUpdate(double delta) => Line?.LateUpdate();

    private TActor? ResolveActor()
    {
        if (ActorPath != null && GetNodeOrNull(ActorPath) is TActor byPath)
            return byPath;

        return FindActor(this);
    }

    private static TActor? FindActor(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            switch (child)
            {
                case TActor actor:
                    return actor;
                case not FlowLineNodeBase:
                {
                    var found = FindActor(child);
                    if (found != null)
                        return found;
                    break;
                }
            }
        }

        return null;
    }

    private static void CollectChildStates(Node node, List<FlowStateNode<TState>> sink)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is FlowLineNodeBase)
                continue;

            if (child is FlowStateNode<TState> stateNode)
                sink.Add(stateNode);

            CollectChildStates(child, sink);
        }
    }
}
