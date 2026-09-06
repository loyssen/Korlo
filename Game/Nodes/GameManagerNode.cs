using Godot;
using Korlo.Godot;

namespace Korlo.Demo;

/// <summary>
/// 游戏的架构入口节点（场景根 GameManager 挂载）。
/// 桩类形态：场景引用的脚本必须位于主程序集（引擎游戏模式只注册主程序集的脚本类），
/// 框架节点基类（KorloGodot 库）经继承进入场景——游戏层在此类上补游戏级配置/扩展。
/// </summary>
[GlobalClass]
public partial class GameManagerNode : ArchitectureViewNode
{
}
