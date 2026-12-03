using Godot;
using Korlo.GodotGame;

namespace Korlo.Demo;

/// <summary>场景流程线（无玩家主体——对应 Unity 版 Flow_Scene；世界持续运行的规律引导者）。</summary>
[GlobalClass]
public partial class SceneFlowLine : FlowLineNode<SceneFlowState>
{
    /// <summary>当前运行关卡（Generating 装配、Running 消费）。</summary>
    public FishWaveData? Level { get; set; }
}
