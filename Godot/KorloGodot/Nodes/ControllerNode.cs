using Godot;
using Korlo.Core;

namespace Korlo.GodotGame;

/// <summary>
/// 表现层节点基类。场景中一切表现层脚本继承此类：
/// 提供 IController 全量能力（发送 Command/Query/Event、注册事件、获取 Module/System/Data/Utility）。
/// 架构引用取自全局访问点 <see cref="Core.Architecture.Interface"/>（由 ArchitectureViewNode 启动时赋值）。
/// </summary>
[GlobalClass]
public partial class ControllerNode : Node, IController
{
    public IArchitecture GetArchitecture() =>
        Core.Architecture.Interface
        ?? throw new InvalidOperationException(
            "Architecture.Interface 未赋值——场景根需要 ArchitectureViewNode 先完成装配。");
}
