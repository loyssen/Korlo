using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>
    /// 模块层接口（Korlo 对 QF 的扩展层）。通用能力的集合容器：
    /// 聚合一批子级 System 统一注册初始化，具备完整的下层获取与事件能力，
    /// 可与其他 Module/System 互相协作。
    /// </summary>
    public interface IModule : IBelongToArchitecture, ICanSetArchitecture, ICanGetModule, ICanGetSystem,
        ICanGetData, ICanGetUtility, ICanSendEvent, IInitializable
    {
    }

    /// <summary>
    /// 模块基类（纯 C# 版）。持有子级系统清单，初始化时按加入顺序逐个注册进架构
    /// （每个系统注册即初始化），全部就绪后再执行 <see cref="OnInit"/>。
    /// 场景挂载形态（Node 版 Module，按 Hierarchy 顺序收集子级）由引擎适配层提供。
    /// </summary>
    public abstract class ModuleBase : IModule
    {
        private IArchitecture? _architecture;
        private readonly List<ISystem> _childSystems = new();

        IArchitecture IBelongToArchitecture.GetArchitecture() =>
            _architecture ?? throw new InvalidOperationException("模块尚未注册到架构，无法获取 Architecture。");

        void ICanSetArchitecture.SetArchitecture(IArchitecture architecture) => _architecture = architecture;

        public bool Initialized { get; set; }

        /// <summary>加入子级系统（适配层扫描场景子节点后按顺序喂入；也可代码装配）。</summary>
        public void AddSystem(ISystem system) => _childSystems.Add(system);

        /// <summary>子级系统清单（只读；收集/分配编排用）。</summary>
        protected IReadOnlyList<ISystem> ChildSystems => _childSystems;

        void IInitializable.Init()
        {
            var architecture = ((IBelongToArchitecture)this).GetArchitecture();

            // 子级系统注册前编排点：需要在其 OnInit 前完成准备（如数据灌装/视图分配）的模块在此覆盖
            OnBeforeRegisterChildren(architecture);

            foreach (var system in _childSystems)
            {
                // 以运行时类型为键注册，注册即初始化（模块初始化期间架构已处于初始化态）
                architecture.RegisterSystem(system.GetType(), system);
            }

            OnInit();
        }

        /// <summary>
        /// 子级系统注册前的编排点（默认空）。此时系统已收集但尚未注册进架构（未触发其 OnInit）——
        /// 需要为子系统预备数据/视图的模块（如 GameplayModuleCore 的灌装与从实例分配）在此完成，
        /// 使子系统 OnInit 内即可安全取用。
        /// </summary>
        protected virtual void OnBeforeRegisterChildren(IArchitecture architecture) { }

        void IInitializable.Deinit() => OnDeinit();

        /// <summary>子级系统全部就绪后的模块初始化入口。</summary>
        protected virtual void OnInit() { }

        protected virtual void OnDeinit() { }
    }
}
