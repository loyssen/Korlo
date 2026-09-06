using Godot;
using Korlo.Adapter;
using Korlo.Core;

namespace Korlo.Demo;

/// <summary>
/// 待机状态：等待投币（C 或 回车）——玩家信号写入数据，数据条件下一帧命中转出。
/// headless 自跑（门禁冒烟覆盖完整循环）；有显示环境走真实输入。
/// 真机形态：设备层（PlayerDevice 对应物）经设备系统写数据，状态只消费；
/// 此处直接轮询键盘是演示简化。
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
        GD.Print("[Flow] 进入 Preview（待机吸引）——按 C 或回车投币开始");

    public override void OnUpdate()
    {
        if (DisplayServer.GetName() == "headless")
        {
            // 等 400 帧（关卡时间轴首批鱼入场）再投币——覆盖击杀/特效路径
            if (++_frame < 400) return;
            var line = GetLine<PlayerFlowLine>()!;
            line.Architecture!.GetData<DemoGameDomain>().Coins.Value = 1;
            GD.Print("[Flow] headless 自跑：模拟投币");
            return;
        }

        if (!Input.IsKeyPressed(Key.C) && !Input.IsKeyPressed(Key.Enter)) return;

        GetLine<PlayerFlowLine>()!.Architecture!.GetData<DemoGameDomain>().Coins.Value = 1;
        GD.Print("[Flow] 投币信号 → Coins=1（数据驱动转换，下一帧生效）");
    }
}
