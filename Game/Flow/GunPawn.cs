using Godot;

namespace Korlo.Demo;

/// <summary>演示玩法主体：玩家炮台（真机接设备输入，此处由流程状态驱动计数）。</summary>
public partial class GunPawn : Node
{
    public int FiredCount;
}
