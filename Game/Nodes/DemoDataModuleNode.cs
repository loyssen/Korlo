using Godot;
using Korlo.Core;
using Korlo.Godot;

namespace Korlo.Demo;

/// <summary>
/// 演示数据模块：场景树中排在玩法模块之前（模块顺序 = 注册顺序 = 初始化顺序）。
/// OnInit 把玩法数据域注册进架构（注册即初始化 → 域 OnDataInit → 注册 DataFiller）。
/// 将来数据管线接入后，此处改为批量注册数据管线装载的域与懒灌装器（阶段 3）。
/// </summary>
public partial class DemoDataModuleNode : ModuleNode
{
    protected override void OnInit()
    {
        Architecture!.RegisterData(new DemoGameDomain());
    }
}
