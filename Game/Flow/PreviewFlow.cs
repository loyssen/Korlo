using Godot;
using Korlo.Adapter;
using Korlo.Core;

namespace Korlo.Demo;

/// <summary>
/// 待机状态：数据条件驱动转出（Preview → Playing）。
/// 第 20 帧模拟投币信号写入数据（真机由设备/系统层写入），数据条件下一帧命中。
/// </summary>
public partial class PreviewFlow : FlowStateNode<PlayerFlowState>
{
    public PreviewFlow() => State = PlayerFlowState.Preview;

    private int _frame;

    public override FlowTransition<PlayerFlowState>[]? Transitions => new[]
    {
        new FlowTransition<PlayerFlowState>(PlayerFlowState.Playing,
            new Condition("DemoGameDomain.Coins", CompareOp.GreaterEqual, 1)),
    };

    public override void OnEnter() =>
        GD.Print("[Flow] 进入 Preview（待机吸引，等待投币）");

    public override void OnUpdate()
    {
        _frame++;
        if (_frame != 20) return;

        var line = GetLine<PlayerFlowLine>()!;
        line.Architecture!.GetData<DemoGameDomain>().Coins.Value = 1;
        GD.Print("[Flow] 第 20 帧：投币信号 → Coins=1（数据驱动转换，下一帧生效）");
    }
}
