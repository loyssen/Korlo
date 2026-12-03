using Godot;
using Korlo.Core;

namespace Korlo.GodotGame;

/// <summary>
/// 系统层节点基类。挂在 ModuleNode 子树下，由模块初始化时按场景树顺序收集注册进架构。
/// 对应 Core 的 AbstractSystem（纯 C# 形态）；OnInit 在注册进架构时触发。
/// </summary>
[GlobalClass]
public partial class SystemNode : Node, ISystem
{
    private IArchitecture? _architecture;

    IArchitecture IBelongToArchitecture.GetArchitecture() =>
        _architecture ?? throw new InvalidOperationException("系统尚未注册到架构（须挂在 ModuleNode 子树下由模块收集）。");

    void ICanSetArchitecture.SetArchitecture(IArchitecture architecture) => _architecture = architecture;

    public bool Initialized { get; set; }

    void IInitializable.Init() => OnInit();

    void IInitializable.Deinit() => OnDeinit();

    /// <summary>系统初始化（注册进架构时触发，此时 Data 层已就绪）。</summary>
    protected virtual void OnInit()
    {
    }

    protected virtual void OnDeinit()
    {
    }
}
