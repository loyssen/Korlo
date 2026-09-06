using Godot;
using Korlo.Adapter;

namespace Korlo.Demo;

/// <summary>
/// 演示鱼（2D 视觉形态）：自绘鱼形（无美术资源依赖），变体色区分；
/// 移动由 MoverCore 驱动（生成系统装配策略）。出界时发 <see cref="RecycleRequested"/>
/// （构造时一次性接线——池复用不叠加订阅），由生成系统决定回池。
/// </summary>
public partial class FishPawn2D : PawnNode2D
{
    /// <summary>请求回收（出界完成时触发；生成系统订阅后回池）。</summary>
    public event Action<FishPawn2D>? RecycleRequested;

    /// <summary>鱼体色（变体区分）。</summary>
    public Color BodyColor = Colors.CornflowerBlue;

    public int SpawnCount;

    public FishPawn2D() => Mover.Completed += _ => RecycleRequested?.Invoke(this);

    public override void OnSpawn() => SpawnCount++;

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
