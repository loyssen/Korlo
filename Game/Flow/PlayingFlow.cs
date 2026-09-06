using Godot;
using Korlo.Adapter;
using Korlo.Core;

namespace Korlo.Demo;

/// <summary>游玩状态：代码条件驱动转出（Playing → Exit，60 帧后）；状态操作面驱动主体（开火）。</summary>
public partial class PlayingFlow : FlowStateNode<PlayerFlowState>
{
    public PlayingFlow() => State = PlayerFlowState.Playing;

    private int _elapsed;

    public override FlowTransition<PlayerFlowState>[]? Transitions => new[]
    {
        new FlowTransition<PlayerFlowState>(PlayerFlowState.Exit),
    };

    public override Func<PlayerFlowState, PlayerFlowState, bool>[]? TransitionConditions =>
        new Func<PlayerFlowState, PlayerFlowState, bool>[] { (_, _) => _elapsed >= 60 };

    public override void OnEnter() =>
        GD.Print("[Flow] 进入 Playing（游玩，主体开火中——转换双轨制之代码条件轨）");

    public override void OnUpdate()
    {
        _elapsed++;

        // 状态操作面影响玩法主体（主动玩法：玩家信号→主体）；
        // 每次开火击杀一条场上鱼——经架构事件通知对象侧（FishSpawnSystem 移除并计分）
        var gun = GetLine<PlayerFlowLine>()!.Actor;
        if (gun != null && _elapsed % 15 == 0)
        {
            gun.FiredCount++;
            GetLine<PlayerFlowLine>()!.Architecture!.SendEvent(new FishKilledEvent
            {
                FishName = "游动鱼",
                PlayerId = 1,
                Volume = 10,
            });
            GD.Print($"[Flow] Playing 第 {_elapsed} 帧：主体开火（累计 {gun.FiredCount}）");
        }
    }
}
