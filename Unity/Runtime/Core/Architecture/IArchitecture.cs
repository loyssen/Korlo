using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>
    /// 架构中枢接口。一切注册/获取/收发的唯一门面：
    /// Module / Data / System / Utility 的注册与获取，Command / Query / Event 的收发，以及生命周期编排。
    /// </summary>
    public interface IArchitecture
    {
        /// <summary>架构是否已完成初始化（初始化后注册的对象会立即初始化）。</summary>
        bool Initialized { get; }

        // ---- 注册（泛型版本以泛型参数为服务类型键） ----

        /// <summary>注册模块。未初始化时收集待 <see cref="Initialize"/> 编排；已初始化时立即初始化。</summary>
        TModule RegisterModule<TModule>(TModule module) where TModule : IModule;

        /// <summary>以指定类型为键注册模块（适配层扫描注册用，免反射泛型）。</summary>
        void RegisterModule(Type registeredType, IModule module);

        /// <summary>注册数据。初始化顺序先于 System 与 Module（数据先行约定）。</summary>
        TData RegisterData<TData>(TData data) where TData : IData;

        /// <summary>以指定类型为键注册数据（适配层/数据管线装载用）。</summary>
        void RegisterData(Type registeredType, IData data);

        /// <summary>注册系统。</summary>
        TSystem RegisterSystem<TSystem>(TSystem system) where TSystem : ISystem;

        /// <summary>以指定类型为键注册系统（模块子级系统注册用）。</summary>
        void RegisterSystem(Type registeredType, ISystem system);

        /// <summary>初始化前按类型列表校验、反射构造并注册工具（public 无参构造）。</summary>
        void RegisterUtilities(params Type[] utilityTypes);

        /// <summary>注册工具。工具无生命周期，注册即生效。</summary>
        TUtility RegisterUtility<TUtility>(TUtility utility) where TUtility : IUtility;

        /// <summary>以指定类型为键注册工具。</summary>
        void RegisterUtility(Type registeredType, IUtility utility);

        // ---- 获取 ----

        /// <summary>获取已注册模块，未注册时抛出明确诊断异常。</summary>
        TModule GetModule<TModule>() where TModule : class, IModule;

        /// <summary>获取已注册数据。</summary>
        TData GetData<TData>() where TData : class, IData;

        /// <summary>获取已注册系统。</summary>
        TSystem GetSystem<TSystem>() where TSystem : class, ISystem;

        /// <summary>获取已注册工具。</summary>
        TUtility GetUtility<TUtility>() where TUtility : class, IUtility;

        /// <summary>按运行时 Type 获取（供条件系统按类型名解析路径）。</summary>
        object GetByType(Type type);

        /// <summary>已注册的全部数据类型（条件系统按类型短名反查；流程线数据条件解析用）。</summary>
        IEnumerable<Type> GetRegisteredDataTypes();

        // ---- 命令与查询 ----

        void SendCommand<TCommand>(TCommand command) where TCommand : ICommand;

        void SendCommand<TCommand>() where TCommand : ICommand, new();

        TResult SendCommand<TResult>(ICommand<TResult> command);

        TResult SendQuery<TResult>(IQuery<TResult> query);

        // ---- 事件 ----

        void SendEvent<TEvent>() where TEvent : new();

        void SendEvent<TEvent>(TEvent e);

        IUnRegister RegisterEvent<TEvent>(Action<TEvent> onEvent);

        void UnRegisterEvent<TEvent>(Action<TEvent> onEvent);

        // ---- 生命周期 ----

        /// <summary>
        /// 编排初始化，顺序固定：全部 Data → 直注册 System → Module（按注册顺序；
        /// 模块初始化时注册其子级系统，逐个立即初始化，再执行模块 OnInit）。
        /// </summary>
        void Initialize();

        /// <summary>反初始化：按 Module → System → Data 的逆序注销，清空容器与 Interface 全局访问点。</summary>
        void Deinit();
    }
}
