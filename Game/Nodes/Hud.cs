using Godot;
using Korlo.Adapter;

namespace Korlo.Demo;

/// <summary>
/// 演示 HUD（View 最小形态）：分数绑定数据域 Score；操作提示随流程状态切换。
/// 架构装配晚于子节点 _Ready（根节点最后就绪）——首帧轮询绑定（一次性）。
/// </summary>
public partial class Hud : ControllerNode
{
    private Label? _scoreLabel;
    private Label? _hintLabel;
    private bool _bound;

    public override void _Ready()
    {
        _scoreLabel = GetNode<Label>("ScoreLabel");
        _hintLabel = GetNode<Label>("HintLabel");
    }

    public override void _Process(double delta)
    {
        if (!_bound)
        {
            var architecture = Korlo.Core.Architecture.Interface;
            if (architecture == null) return; // 装配未完成，下一帧再试

            var domain = architecture.GetData<DemoGameDomain>();
            void Refresh(int value) => _scoreLabel!.Text = $"分数 {value}";
            domain.Score.Register(Refresh);
            Refresh(domain.Score.Value);
            _bound = true;
        }

        // 操作提示跟随流程状态（轮询；量小无碍）
        _hintLabel!.Text = CurrentStateHint();
    }

    private static string CurrentStateHint()
    {
        var line = Korlo.Core.Architecture.Interface?.GetModule<DemoFlowModule>()?
            .GetFlowline<PlayerFlowLine>();
        return line?.CurrentState switch
        {
            PlayerFlowState.Preview => "按 C 投币开始",
            PlayerFlowState.Playing => "空格开火（12 发）",
            PlayerFlowState.Exit => "结算中…",
            _ => "",
        };
    }
}
