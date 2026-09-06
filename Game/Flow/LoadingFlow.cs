using Godot;
using Korlo.Adapter;

namespace Korlo.Demo;

/// <summary>装载态：模拟装载耗时后手动转出（转换双轨制之手动轨演示——本态无配置转换）。</summary>
public partial class LoadingFlow : FlowStateNode<SceneFlowState>
{
    public LoadingFlow() => State = SceneFlowState.Loading;

    private int _frame;

    public override void OnEnter() =>
        GD.Print("[Scene] 进入 Loading（场景装载，2 帧后手动转出）");

    public override void OnUpdate()
    {
        if (++_frame < 2) return;

        GetLine<SceneFlowLine>()!.ChangeFlow(SceneFlowState.Generating);
    }
}
