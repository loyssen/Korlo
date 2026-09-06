using Godot;
using Korlo.Adapter;

namespace Korlo.Demo;

/// <summary>
/// 演示 HUD（View 最小形态）：分数标签绑定数据域 Score。
/// 架构装配晚于子节点 _Ready（根节点最后就绪）——首帧轮询绑定（一次性）。
/// </summary>
public partial class Hud : ControllerNode
{
    private Label? _scoreLabel;
    private bool _bound;

    public override void _Ready() =>
        _scoreLabel = GetNode<Label>("ScoreLabel");

    public override void _Process(double delta)
    {
        if (_bound) return;

        var architecture = Korlo.Core.Architecture.Interface;
        if (architecture == null) return; // 装配未完成，下一帧再试

        var domain = architecture.GetData<DemoGameDomain>();
        void Refresh(int value) => _scoreLabel!.Text = $"分数 {value}";
        domain.Score.Register(Refresh);
        Refresh(domain.Score.Value);
        _bound = true;
    }
}
