using Godot;
using Korlo.Adapter;
using Korlo.Core;

namespace Korlo.Demo;

/// <summary>
/// 游玩状态：空格开火（按下沿检测，一次一炮）——击杀经架构事件通知对象侧；
/// 打完 12 发（弹尽）经代码条件转出退场。headless 自跑（门禁冒烟覆盖完整循环）。
/// </summary>
public partial class PlayingFlow : FlowStateNode<PlayerFlowState>
{
    private const int Ammo = 12;

    public PlayingFlow() => State = PlayerFlowState.Playing;

    private bool _spaceWasDown;
    private int _headlessFrame;

    public override FlowTransition<PlayerFlowState>[]? Transitions => new[]
    {
        new FlowTransition<PlayerFlowState>(PlayerFlowState.Exit),
    };

    public override Func<PlayerFlowState, PlayerFlowState, bool>[]? TransitionConditions =>
        new Func<PlayerFlowState, PlayerFlowState, bool>[]
        {
            (_, _) => GetLine<PlayerFlowLine>()!.Actor?.FiredCount >= Ammo,
        };

    public override void OnEnter() =>
        GD.Print("[Flow] 进入 Playing——空格开火（弹尽 12 发退场）");

    public override void OnUpdate()
    {
        var gun = GetLine<PlayerFlowLine>()!.Actor;
        if (gun == null) return;

        // headless 自跑演示：每 10 帧自动开火
        if (DisplayServer.GetName() == "headless")
        {
            if (++_headlessFrame % 10 == 0)
                Fire(gun);
            return;
        }

        var spaceDown = Input.IsKeyPressed(Key.Space);
        if (spaceDown && !_spaceWasDown)
            Fire(gun);

        _spaceWasDown = spaceDown;
    }

    private void Fire(GunPawn gun)
    {
        gun.FiredCount++;
        GetLine<PlayerFlowLine>()!.Architecture!.SendEvent(new FishKilledEvent
        {
            FishName = "游动鱼",
            PlayerId = 1,
            Volume = 10,
        });
        GD.Print($"[Flow] 开火（{gun.FiredCount}/{Ammo}）");
    }
}
