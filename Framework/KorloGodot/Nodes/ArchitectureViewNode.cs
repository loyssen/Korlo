using Godot;
using Korlo.Core;

namespace Korlo.Adapter;

/// <summary>
/// 架构入口节点。挂场景根（GameManager）：
/// _Ready 时创建架构实例、赋值 <see cref="Core.Architecture.Interface"/>、
/// 按场景树顺序注册全部后代 ModuleNode，随后 <see cref="Core.Architecture.Initialize"/>
/// （Data → 直注册 System → Module 的编排见框架设计文档 §3.3）。
/// _ExitTree 时 Deinit 并清除 Interface。
/// </summary>
[GlobalClass]
public partial class ArchitectureViewNode : ControllerNode
{
    private Core.Architecture? _architecture;

    /// <summary>本场景持有的架构实例（装配后可用）。</summary>
    public Core.Architecture? Architecture => _architecture;

    public override void _Ready()
    {
        if (_architecture != null)
            return; // 幂等（重复 Ready 防护）

        // Core 日志接管为引擎日志（组合根职责：框架日志从这里起进 Godot 控制台）
        Core.KorloLog.InfoSink = m => GD.Print(m);
        Core.KorloLog.WarningSink = m => GD.PushWarning(m);
        Core.KorloLog.ErrorSink = m => GD.PushError(m);

        var architecture = new Core.Architecture();
        _architecture = architecture;
        Core.Architecture.Interface = architecture;

        var modules = new List<ModuleNode>();
        CollectModules(this, modules);
        foreach (var module in modules)
            architecture.RegisterModule(module.GetType(), module);

        architecture.Initialize();
    }

    public override void _ExitTree()
    {
        _architecture?.Deinit();
        _architecture = null;
    }

    /// <summary>按场景树顺序收集全部后代模块（父模块先于其嵌套模块注册）。</summary>
    private static void CollectModules(Node node, List<ModuleNode> sink)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is ModuleNode module)
                sink.Add(module);

            CollectModules(child, sink);
        }
    }
}
