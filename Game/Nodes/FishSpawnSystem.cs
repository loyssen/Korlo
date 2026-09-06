using Godot;
using Korlo.Adapter;
using Korlo.Core;

namespace Korlo.Demo;

/// <summary>演示鱼（纯逻辑 Pawn：无视觉，仅验证池生命周期）。</summary>
public partial class FishPawn : PawnNode
{
    public int SpawnCount;

    public override void OnSpawn() => SpawnCount++;
}

/// <summary>
/// 演示池化系统：注册分组变体（fishA_01 权重 7 / fishA_02 权重 3），
/// 验证加权随机、租借/归还复用（同引用）、池描述观测。
/// </summary>
public partial class FishSpawnSystem : GameplaySystemNode<DemoGameDomain>, IUpdate
{
    private readonly List<PawnNode> _alive = new();
    private PawnNode? _recycled;
    private int _frame;

    protected override void OnDomainBound()
    {
        var pool = this.GetModule<PoolModule>();
        pool.RegisterFactory<FishPawn>("fishA_01", () => new FishPawn(), preload: 1, weight: 7);
        pool.RegisterFactory<FishPawn>("fishA_02", () => new FishPawn(), weight: 3);
        GD.Print($"[Demo][Pool] 已注册分组 fishA（01 权重7 / 02 权重3）。{string.Join("; ", pool.Describe())}");
        this.RegisterTick(); // 逐帧驱动（UpdateDispatcher）
    }

    public void OnUpdate(double delta)
    {
        _frame++;
        var pool = this.GetModule<PoolModule>();

        switch (_frame)
        {
            case 15:
                for (var i = 0; i < 5; i++)
                {
                    var fish = pool.Spawn<FishPawn>("fishA"); // 组名 → 加权随机变体
                    if (fish == null) continue;
                    _alive.Add(fish);
                    GD.Print($"[Demo][Pool] spawn#{i + 1}：变体={fish.PoolName}（实例 {fish.GetInstanceId():X}，OnSpawn 第 {fish.SpawnCount} 次）");
                }

                break;
            case 45:
                _recycled = _alive[0];
                pool.Despawn(_recycled); // 归还 → OnDespawn + 停进程 + 入缓存
                GD.Print($"[Demo][Pool] despawn 实例 {_recycled.GetInstanceId():X}（缓存复用待验证）");
                break;
            case 75:
                // 精确名租借（确定性命中归还实例所在的池）——验证同引用复用
                var again = pool.Spawn<FishPawn>("fishA_01");
                var reused = again != null && again.GetInstanceId() == _recycled?.GetInstanceId();
                GD.Print($"[Demo][Pool] 再租借 fishA_01 → 实例 {again?.GetInstanceId():X}，"
                         + $"与归还实例同引用={reused}（OnSpawn 第 {again?.SpawnCount} 次，池复用{(reused ? "✓" : "✗")}）");
                break;
        }
    }
}
