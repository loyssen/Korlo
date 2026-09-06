using Godot;
using Korlo.Adapter;
using Korlo.Core;

namespace Korlo.Demo;

/// <summary>
/// 生成态（关卡规律装配）：装载管线波次表（FishWaveData）进玩法数据域，
/// 选定关卡后经代码条件转出运行态。关卡即规律——约定这关有哪些交互物与时间轴（§9.3）。
/// </summary>
public partial class GeneratingFlow : FlowStateNode<SceneFlowState>
{
    public GeneratingFlow() => State = SceneFlowState.Generating;


    public override FlowTransition<SceneFlowState>[]? Transitions => new[]
    {
        new FlowTransition<SceneFlowState>(SceneFlowState.Running),
    };

    public override Func<SceneFlowState, SceneFlowState, bool>[]? TransitionConditions =>
        new Func<SceneFlowState, SceneFlowState, bool>[]
        {
            (_, _) => GetLine<SceneFlowLine>()!.Level != null,
        };

    public override void OnEnter()
    {
        var architecture = GetLine<SceneFlowLine>()!.Architecture!;
        var gameplay = architecture.GetModule<GameplayModule>();

        // 关卡模板入数据域（外界唯一写入口 = 模块 API）
        var levels = JsonTemplateLoader.Load<FishWaveData>("res://GameData/FishWaveData.json");
        gameplay.Data.InitData(levels);
        GetLine<SceneFlowLine>()!.Level = levels[0];
        var level = levels[0];

        GD.Print($"[Scene] 进入 Generating：装载关卡 {levels.Length} 个，选定《{level.Name}》"
                 + $"（时长 {level.Duration:F0}s，时间轴 {level.Timeline?.Count ?? 0} 事件）");
    }
}
