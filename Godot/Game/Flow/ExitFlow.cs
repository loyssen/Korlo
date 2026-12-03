using Godot;
using Korlo.GodotGame;

namespace Korlo.Demo;

/// <summary>退场状态：结算——打开结算面板（再来一局入口）。</summary>
public partial class ExitFlow : FlowStateNode<PlayerFlowState>
{
	public ExitFlow() => State = PlayerFlowState.Exit;

	public override void OnEnter()
	{
		GD.Print("[Flow] 进入 Exit（退场结算）");
		GetLine<PlayerFlowLine>()!.Architecture!.GetModule<GameViewModule>().OpenView<GameOverView>();
	}
}
