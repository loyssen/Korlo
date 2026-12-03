using Godot;
using Korlo.GodotGame;
using Korlo.Core;

namespace Korlo.Demo;

/// <summary>
/// 运行态（世界持续运行）：关卡时钟驱动时间轴——按关卡的 Timeline 触发点发出
/// <see cref="WaveEvent"/>（经架构事件通知 Pool 侧生成；流程间协作 = 经架构间接影响）。
/// 时钟走完关卡时长后循环时间轴（世界持续变化的表述）。
/// </summary>
public partial class RunningFlow : FlowStateNode<SceneFlowState>
{
    public RunningFlow() => State = SceneFlowState.Running;

    private double _elapsed;
    private double _lastDelta;
    private int _nextTimelineIndex;

    public override void OnEnter()
    {
        _elapsed = 0;
        _nextTimelineIndex = 0;
        GD.Print("[Scene] 进入 Running（关卡时钟启动，时间轴驱动鱼群生成）");
    }

    /// <summary>状态节点自身的帧回调存 delta（IFlowState.OnUpdate 无参——同帧同序）。</summary>
    public override void _Process(double delta) => _lastDelta = delta;

    public override void OnUpdate()
    {
        var line = GetLine<SceneFlowLine>()!;
        var level = line.Level;
        var timeline = level?.Timeline;
        if (level == null || timeline == null || timeline.Count == 0) return;

        _elapsed += _lastDelta;

        // 时间轴到点触发（按 TriggerTime 升序消费；时钟循环）
        while (_nextTimelineIndex < timeline.Count &&
               _elapsed >= timeline[_nextTimelineIndex].TriggerTime)
        {
            var entry = timeline[_nextTimelineIndex++];
            line.Architecture!.SendEvent(new WaveEvent { Name = $"{level.Name}#{entry.EventId}" });
        }

        if (_elapsed < level.Duration) return;

        _elapsed = 0;
        _nextTimelineIndex = 0;
        GD.Print($"[Scene] 关卡时长走完，时间轴循环（世界持续运行）");
    }
}
