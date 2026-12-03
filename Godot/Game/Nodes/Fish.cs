using Godot;
using Korlo.GodotGame;

namespace Korlo.Demo;

/// <summary>
/// 演示鱼（2D 视觉形态）：自绘鱼形（无美术资源依赖），变体色区分；
/// 移动由 MoverCore 驱动（生成系统装配策略）。出界时发 <see cref="RecycleRequested"/>
/// （构造时一次性接线——池复用不叠加订阅），由生成系统决定回池。
/// </summary>
public partial class Fish : PawnNode2D
{
    /// <summary>请求回收（出界完成时触发；生成系统订阅后回池）。</summary>
    public event Action<Fish>? RecycleRequested;

    /// <summary>鱼体色（变体区分）。</summary>
    public Color BodyColor = Colors.CornflowerBlue;

    public int SpawnCount;

    /// <summary>已承受击中次数（大鱼二段：首击减速，二击回收）。</summary>
    public int Hits;

    /// <summary>体积（目标评分用：大鱼目标更大更易被选中）。</summary>
    public float BodyVolume = 1f;

    public Fish() => Mover.Completed += _ => RecycleRequested?.Invoke(this);

    public override void OnSpawn()
    {
        SpawnCount++;
        Hits = 0;
        Mover.SpeedScale = 1f;   // 复用实例复位（上一次出场的减速不带入）
        Modulate = Colors.White;
    }

    /// <summary>是否大鱼（二段击杀：首击减速受创、二击回收）。</summary>
    public bool IsBigFish => PoolName == "fishA_02";

    /// <summary>承受一次击中：返回 true = 本次击杀（大鱼二段，其余一击）。</summary>
    public bool TakeHit()
    {
        Hits++;
        var killed = !IsBigFish || Hits >= 2;
        if (!killed)
        {
            Mover.SpeedScale = 0.5f; // 首击减速 50%
            Modulate = new Color(1f, 0.6f, 0.6f); // 受创泛红
        }
        return killed;
    }


    public override void _Draw()
    {
        // 身体（椭圆近似：圆 + 横向拉伸）+ 尾鳍（三角）
        DrawSetTransform(new Vector2(), 0, new Vector2(1.6f, 1f));
        DrawCircle(Vector2.Zero, 14f, BodyColor);
        DrawSetTransform(new Vector2(), 0, Vector2.One);
        DrawColoredPolygon(
            new[]
            {
                new Vector2(-18, 0),
                new Vector2(-32, -10),
                new Vector2(-32, 10),
            },
            BodyColor.Darkened(0.2f));
        // 眼睛
        DrawCircle(new Vector2(12, -4), 2.5f, Colors.Black);
    }
}
