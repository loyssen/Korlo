using Godot;
using Korlo.Adapter;
using Korlo.Core;

namespace Korlo.Demo;

/// <summary>
/// 鱼群生成系统（Pool 模块）：注册视觉鱼变体并持续生成——左侧入场向右游动，
/// 出界自动回池；订阅击杀事件（玩法侧经事件通知对象侧）随机移除场上鱼并计分。
/// </summary>
public partial class FishSpawnSystem : SystemNode, IUpdate
{
    private static readonly Color Variant01 = Colors.CornflowerBlue;
    private static readonly Color Variant02 = Colors.Gold;

    private readonly FastList<FishPawn2D> _alive = new();
    private readonly HashSet<FishPawn2D> _wired = new(); // 已接回收线的鱼（池复用只接一次）
    private System.Numerics.Vector2 _boundsMin;
    private System.Numerics.Vector2 _boundsMax;
    private int _frame;
    private Random _random = new();

    protected override void OnInit()
    {
        var pool = this.GetModule<PoolModule>();
        pool.RegisterFactory<FishPawn2D>("fishA_01", () => new FishPawn2D { BodyColor = Variant01 },
            preload: 3, weight: 7);
        pool.RegisterFactory<FishPawn2D>("fishA_02", () => new FishPawn2D { BodyColor = Variant02 },
            weight: 3);
        pool.RegisterFactory<ScoreEffect>("score", () => new ScoreEffect());

        // 活动域：视口 ± 边界余量（出界即完成回收）
        var rect = GetViewport().GetVisibleRect();
        _boundsMin = new System.Numerics.Vector2(-80f, -80f);
        _boundsMax = new System.Numerics.Vector2(rect.Size.X + 80f, rect.Size.Y + 80f);

        // 击杀事件（玩法侧发出）→ 对象侧移除 + 计分
        this.RegisterEvent<FishKilledEvent>(OnFishKilled);
        // 波次事件（场景流程时间轴发出）→ 对象侧生成（流程间协作 = 经架构间接影响）
        this.RegisterEvent<WaveEvent>(_ =>
        {
            SpawnFish();
            SpawnFish();
        });

        GD.Print("[Pool] 已注册视觉鱼分组 fishA（01 蓝×7 / 02 金×3），生成节奏由场景流程时间轴驱动");

        this.RegisterTick(); // 逐帧驱动
    }

    private void OnFishKilled(FishKilledEvent e)
    {
        if (_alive.Count == 0) return;

        var victim = _alive[_random.Next(_alive.Count)];
        var view = this.GetModule<GameViewModule>();
        var effect = view.CreateEffect<ScoreEffect>("score");
        if (effect != null)
        {
            effect.Setup("+10", victim.Position);
            effect.Play(); // 小额飘字直 Play 并发（各自独立 0.8s 淡出）；
                           // EnqueueEffect 队列是给大奖演出按序播放用的（不并发）
        }

        DespawnFish(victim);
        // System→Data 为上层改下层：方法直调（Command 轨道是对 Controller 层的要求）
        this.GetData<DemoGameDomain>().Score.Value += 10;

        GD.Print($"[Pool] 击杀 {e.FishName}（玩家 {e.PlayerId}）→ 回收 {victim.PoolName}，+10 分");
    }

    public void OnUpdate(double delta)
    {
        _frame++;
    }

    private void SpawnFish()
    {
        var fish = this.GetModule<PoolModule>().Spawn<FishPawn2D>("fishA");
        if (fish == null) return;

        // 装配移动：左侧场外入场，向右游，速度随机
        var ctx = fish.Mover.Context;
        ctx.Position = new System.Numerics.Vector2(-60f, 60f + _random.NextSingle() * (_boundsMax.Y - 120f));
        ctx.Direction = System.Numerics.Vector2.UnitX;
        ctx.Speed = 80f + _random.NextSingle() * 100f;
        ctx.BoundsMin = _boundsMin;
        ctx.BoundsMax = _boundsMax;
        fish.Mover.SetStrategy(new LinearMove());

        // 出界回收：池复用实例只首次接线（避免每次生成的方法组委托分配）
        if (_wired.Add(fish))
            fish.RecycleRequested += OnFishRecycle;
        _alive.Add(fish);
    }

    private void OnFishRecycle(FishPawn2D fish) => DespawnFish(fish);

    private void DespawnFish(FishPawn2D fish)
    {
        _alive.Remove(fish);
        this.GetModule<PoolModule>().Despawn(fish);
    } // 回收线保留接线：池复用实例再次出场直接复用（无需重接）
}
