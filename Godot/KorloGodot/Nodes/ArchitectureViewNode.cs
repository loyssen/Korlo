using Godot;
using Korlo.Core;

namespace Korlo.GodotGame;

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

    /// <summary>游戏声明的工具类型；仅启动时反射构造，构造函数不获取其他层。</summary>
    protected virtual Type[] UtilityTypes => Type.EmptyTypes;

    /// <summary>全部工具注册后配置；先于模块注册和 Data/System/Module 初始化。</summary>
    protected virtual void ConfigureUtilities(IArchitecture architecture) { }

    public override void _Ready()
    {
        if (_architecture != null)
            return; // 幂等（重复 Ready 防护）

        NativeLoader.EnsureLoaded(); // Rust 算法库预加载（组合根职责）

        // Core 日志接管为引擎日志（组合根职责：框架日志从这里起进 Godot 控制台）
        Core.KorloLog.InfoSink = m => GD.Print(m);
        Core.KorloLog.WarningSink = m => GD.PushWarning(m);
        Core.KorloLog.ErrorSink = m => GD.PushError(m);

        var architecture = new Core.Architecture();
        _architecture = architecture;
        Core.Architecture.Interface = architecture;

        try
        {
            architecture.RegisterUtilities(UtilityTypes);
            ConfigureUtilities(architecture);
        }
        catch
        {
            architecture.Deinit();
            _architecture = null;
            throw;
        }

        var modules = new List<ModuleNode>();
        CollectModules(this, modules);
        foreach (var module in modules)
        {
            architecture.RegisterModule(module.GetType(), module);

            // 框架基类别名注册（同一实例多键）：游戏桩类（如 PawnModule : PawnModuleNode）
            // 按具体类型注册，框架代码按基类型取模块（GetModule<PawnModuleNode>）须经别名解析；
            // 止于 ModuleNode 本身（多模块会撞键）
            for (var t = module.GetType().BaseType;
                 t != null && t != typeof(ModuleNode) && t.Namespace == typeof(ModuleNode).Namespace;
                 t = t.BaseType)
            {
                architecture.RegisterModule(t, module);
            }
        }

        architecture.Initialize();
        OnAssembled();
    }

    /// <summary>架构装配完成钩子（Initialize 之后调用；常驻视图打开等一次性启动动作在此）。</summary>
    protected virtual void OnAssembled()
    {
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
