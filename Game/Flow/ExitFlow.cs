using Godot;
using Korlo.Adapter;

namespace Korlo.Demo;

/// <summary>退场状态：结算。</summary>
public partial class ExitFlow : FlowStateNode<PlayerFlowState>
{
    public ExitFlow() => State = PlayerFlowState.Exit;

    public override void OnEnter() =>
        GD.Print("[Flow] 进入 Exit（退场结算，流程结束）");
}
