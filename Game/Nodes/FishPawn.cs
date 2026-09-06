using Korlo.Adapter;

namespace Korlo.Demo;

/// <summary>演示鱼（纯逻辑 Pawn：无视觉，仅验证池生命周期）。</summary>
public partial class FishPawn : PawnNode
{
    public int SpawnCount;

    public override void OnSpawn() => SpawnCount++;
}
