using Godot;
using Korlo.GodotGame;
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

    /// <summary>共享直线策略（LinearMove 无实例状态，跨角色复用免每次生成分配）。</summary>
    private static readonly LinearMove SharedLinear = new();

    private readonly FastList<Fish> _alive = new();
    private readonly HashSet<Fish> _wired = new(); // 已接回收线的鱼（池复用只接一次）
    private System.Numerics.Vector2 _boundsMin;
    private System.Numerics.Vector2 _boundsMax;
    private int _frame;
    private Random _random = new();

    protected override void OnInit()
    {
        var pool = this.GetModule<PawnModule>();
        pool.RegisterFactory<Fish>("fishA_01", () => new Fish { BodyColor = Variant01, BodyVolume = 1f },
            preload: 3, weight: 7);
        pool.RegisterFactory<Fish>("fishA_02",
            () => new Fish { BodyColor = Variant02, BodyVolume = 2.5f }, weight: 3);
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

        var victim = PickTargetByScore();
        var view = this.GetModule<GameViewModule>();

        if (!victim.TakeHit())
        {
            // 大鱼首击：减速受创，不回收
            var slowEffect = view.CreateEffect<ScoreEffect>("score");
            slowEffect?.Setup("减速!", victim.Position);
            slowEffect?.Play();
            GD.Print($"[Pool] 命中 {victim.PoolName}（大鱼首击：减速 50%）");
            return;
        }

        var effect = view.CreateEffect<ScoreEffect>("score");
        if (effect != null)
        {
            var score = victim.PoolName == "fishA_02" ? 20 : 10;
            effect.Setup($"+{score}", victim.Position);
            effect.Play(); // 小额飘字直 Play 并发；EnqueueEffect 队列留给大奖演出按序播放
        }

        DespawnFish(victim);
        // System→Data 为上层改下层：方法直调（Command 轨道是对 Controller 层的要求）
        var gain = victim.PoolName == "fishA_02" ? 20 : 10;
        this.GetData<DemoGameDomain>().Score.Value += gain;

        GD.Print($"[Pool] 击杀 {e.FishName}（玩家 {e.PlayerId}）→ 回收 {victim.PoolName}，+{gain} 分");
    }

    public void OnUpdate(double delta)
    {
        _frame++;
    }

    private void SpawnFish()
    {
        var fish = this.GetModule<PawnModule>().Spawn<Fish>("fishA");
        if (fish == null) return;

        // 装配移动：左侧场外入场；蓝鱼直线（共享策略实例），金鱼波浪路点（按出生点构造）
        var y = 60f + _random.NextSingle() * (_boundsMax.Y - 120f);
        var ctx = fish.Mover.Context;
        ctx.Position = new System.Numerics.Vector2(-60f, y);
        ctx.Direction = System.Numerics.Vector2.UnitX;
        ctx.Speed = 80f + _random.NextSingle() * 100f;
        ctx.BoundsMin = _boundsMin;
        ctx.BoundsMax = _boundsMax;

        if (fish.PoolName == "fishA_02")
        {
            // 波浪路点：正弦上下摆动向右推进
            var waypoints = new System.Numerics.Vector2[8];
            for (var i = 0; i < waypoints.Length; i++)
            {
                var x = -60f + (i + 1) * ((_boundsMax.X + 80f) / waypoints.Length);
                waypoints[i] = new System.Numerics.Vector2(x, y + (i % 2 == 0 ? -50f : 50f));
            }
            fish.Mover.SetStrategy(new WaypointsMove(waypoints));
        }
        else
        {
            fish.Mover.AddStrategy(SharedLinear); // 注册表共享实例（池复用免每次 new）
            fish.Mover.ApplyDefaultStrategy();
        }

        // 出界回收：池复用实例只首次接线（避免每次生成的方法组委托分配）
        if (_wired.Add(fish))
            fish.RecycleRequested += OnFishRecycle;
        _alive.Add(fish);
    }

    private void OnFishRecycle(Fish fish) => DespawnFish(fish);

    /// <summary>开火目标选择（Rust 算法层）：体积大、距炮位近者优先——替代纯随机。</summary>
    private Fish PickTargetByScore()
    {
        var rect = GetViewport().GetVisibleRect();
        var (gunX, gunY) = (rect.Size.X / 2f, rect.Size.Y); // 炮位：底部中点

        Fish? best = null;
        var bestScore = float.MinValue;
        foreach (var fish in _alive)
        {
            if (fish == null) continue;
            var score = NativeAlgorithms.HitScore(
                fish.Position.X, fish.Position.Y, fish.BodyVolume, gunX, gunY);
            if (score <= bestScore) continue;
            bestScore = score;
            best = fish;
        }

        return best ?? _alive[0];
    }

    private void DespawnFish(Fish fish)
    {
        _alive.Remove(fish);
        this.GetModule<PawnModule>().Despawn(fish);
    } // 回收线保留接线：池复用实例再次出场直接复用（无需重接）
}
