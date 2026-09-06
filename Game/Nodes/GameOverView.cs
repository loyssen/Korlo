using Godot;
using Korlo.Adapter;
using Korlo.Core;

namespace Korlo.Demo;

/// <summary>
/// 结算面板（Exit 流程态打开）：显示最终分数；"再来一局"按钮经关口重置对局
/// （视图 = 表现层关卡口：引擎信号翻译为流程操作与数据重置）。
/// </summary>
public partial class GameOverView : ViewNode
{
    private Label? _scoreLabel;

    public override void _Ready()
    {
        _scoreLabel = GetNode<Label>("FinalScore");
        GetNode<Button>("RestartButton").Pressed += OnRestartPressed;
    }

    public override void OnOpen()
    {
        var domain = this.GetData<DemoGameDomain>();
        _scoreLabel!.Text = $"最终分数 {domain.Score.Value}";
    }

    /// <summary>关口：按钮信号 → 关面板 + 重置对局数据 + 流程回待机。</summary>
    private void OnRestartPressed()
    {
        var domain = this.GetData<DemoGameDomain>();
        domain.Coins.Value = 0;
        domain.Score.Value = 0;

        GetArchitecture().GetModule<DemoFlowModule>()
            .GetFlowline<PlayerFlowLine>()!
            .GetNode<GunPawn>("Gun").FiredCount = 0;
        GetArchitecture().GetModule<DemoFlowModule>()
            .GetFlowline<PlayerFlowLine>()!
            .ChangeFlow(PlayerFlowState.Preview);

        GetArchitecture().GetModule<GameViewModule>().CloseView<GameOverView>();
        GD.Print("[View] 再来一局：重置完成，回 Preview");
    }
}
