using Godot;
using Korlo.Core;

namespace Korlo.Godot;

/// <summary>
/// 模块层节点基类。挂在 ArchitectureViewNode（场景根 GameManager）子树下，
/// _Ready 时按场景树顺序收集后代 SystemNode（嵌套 ModuleNode 子树除外——归嵌套模块所有）；
/// 架构 Initialize 时统一注册（子级系统逐个注册即初始化）再执行 OnInit。
/// 对应 Core 的 ModuleBase（纯 C# 形态）；场景树顺序 = Unity 版的 Hierarchy 顺序。
/// </summary>
[GlobalClass]
public partial class ModuleNode : Node, IModule
{
    private IArchitecture? _architecture;
    private readonly List<ISystem> _childSystems = new();

    IArchitecture IBelongToArchitecture.GetArchitecture() =>
        _architecture ?? throw new InvalidOperationException("模块尚未注册到架构（须挂在 ArchitectureViewNode 子树下由根节点收集）。");

    void ICanSetArchitecture.SetArchitecture(IArchitecture architecture) => _architecture = architecture;

    public bool Initialized { get; set; }

    public override void _Ready()
    {
        CollectChildSystems(this);
    }

    /// <summary>加入子级系统（代码装配用；场景扫描在 _Ready 自动完成）。</summary>
    public void AddSystem(ISystem system) => _childSystems.Add(system);

    void IInitializable.Init()
    {
        var architecture = ((IBelongToArchitecture)this).GetArchitecture();
        foreach (var system in _childSystems)
            architecture.RegisterSystem(system.GetType(), system);

        OnInit();
    }

    void IInitializable.Deinit() => OnDeinit();

    /// <summary>子级系统全部就绪后的模块初始化入口。</summary>
    protected virtual void OnInit()
    {
    }

    protected virtual void OnDeinit()
    {
    }

    private void CollectChildSystems(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is ModuleNode)
                continue; // 嵌套模块子树的系统归嵌套模块所有

            if (child is SystemNode systemNode)
                _childSystems.Add(systemNode);

            CollectChildSystems(child);
        }
    }
}
