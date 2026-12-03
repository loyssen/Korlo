using Korlo.Core;
using Godot;
using Korlo.GodotGame;

namespace Korlo.Demo;

/// <summary>
/// 常驻 HUD 视图（正规 View 形态）：OnOpen 时绑定数据域（打开时机晚于架构装配，
/// 免首帧轮询）；操作提示随流程状态刷新。
/// </summary>
public partial class HudView : ViewNode
{
    private Label? _scoreLabel;
    private Label? _hintLabel;

    public override void _Ready()
    {
        _scoreLabel = GetNode<Label>("ScoreLabel");
        _hintLabel = GetNode<Label>("HintLabel");
    }

    private bool _scoreBound;

    public override void OnOpen()
    {
        if (_scoreBound) return; // 关而复开不重复订阅
        _scoreBound = true;
        var domain = this.GetData<DemoGameDomain>();
        void Refresh(int value) => _scoreLabel!.Text = $"分数 {value}";
        domain.Score.Register(Refresh);
        Refresh(domain.Score.Value);
    }

    private string? _lastHint;

    public override void _Process(double delta)
    {
        var hint = CurrentStateHint();
        if (hint == _lastHint) return; // 变更才赋值——避免每帧托管→原生字符串封送分配
        _lastHint = hint;
        _hintLabel!.Text = hint;
    }

    private string CurrentStateHint()
    {
        var line = GetArchitecture().GetModule<DemoFlowModule>().GetFlowline<PlayerFlowLine>();
        return line?.CurrentState switch
        {
            PlayerFlowState.Preview => "按 C 投币开始",
            PlayerFlowState.Playing => "空格开火（12 发）",
            PlayerFlowState.Exit => "结算中…",
            _ => "",
        };
    }
}
