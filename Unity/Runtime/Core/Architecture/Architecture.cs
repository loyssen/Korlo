using System;
using System.Collections.Generic;
using System.Linq;
namespace Korlo.Core
{

    /// <summary>
    /// 架构中枢实现。纯实例类，无静态状态——测试与多架构场景各自持有实例互不污染；
    /// 游戏入口可通过 <see cref="Interface"/> 挂全局访问点（由适配层在启动/销毁时赋值/清除）。
    /// </summary>
    public class Architecture : IArchitecture
    {
        private static IArchitecture? _interface;

        /// <summary>
        /// 全局架构访问点（对应 QF 的 <c>Architecture&lt;T&gt;.Interface</c>）。
        /// 与 QF 的差别：不懒创建——适配层启动时赋值、销毁时清除，未赋值即为 null（暴露接线错误而非静默兜底）。
        /// </summary>
        public static IArchitecture? Interface
        {
            get => _interface;
            set => _interface = value;
        }

        private readonly IocContainer _container = new();
        private readonly TypeEventSystem _eventSystem = new();
        private readonly List<IModule> _modules = new();
        private readonly List<IData> _datas = new();
        private readonly List<ISystem> _systems = new();

        public bool Initialized { get; private set; }

        // ---- 注册 ----

        public TModule RegisterModule<TModule>(TModule module) where TModule : IModule
        {
            RegisterModule(typeof(TModule), module);
            return module;
        }

        public void RegisterModule(Type registeredType, IModule module)
        {
            ValidateRegistration(registeredType, module, "模块");
            module.SetArchitecture(this);
            _container.Register(registeredType, module);
            _modules.Add(module);

            if (Initialized && !module.Initialized)
            {
                module.Init();
                module.Initialized = true;
            }
        }

        public TData RegisterData<TData>(TData data) where TData : IData
        {
            RegisterData(typeof(TData), data);
            return data;
        }

        public void RegisterData(Type registeredType, IData data)
        {
            ValidateRegistration(registeredType, data, "数据");
            data.SetArchitecture(this);
            _container.Register(registeredType, data);
            _datas.Add(data);

            if (Initialized && !data.Initialized)
            {
                data.Init();
                data.Initialized = true;
            }
        }

        public TSystem RegisterSystem<TSystem>(TSystem system) where TSystem : ISystem
        {
            RegisterSystem(typeof(TSystem), system);
            return system;
        }

        public void RegisterSystem(Type registeredType, ISystem system)
        {
            ValidateRegistration(registeredType, system, "系统");
            system.SetArchitecture(this);
            _container.Register(registeredType, system);
            _systems.Add(system);

            if (Initialized && !system.Initialized)
            {
                system.Init();
                system.Initialized = true;
            }
        }

        /// <summary>启动期按类型列表反射注册工具；先校验和构造全部类型，再发布到容器。</summary>
        public void RegisterUtilities(params Type[] utilityTypes)
        {
            if (utilityTypes == null) throw new ArgumentNullException(nameof(utilityTypes));
            if (Initialized) throw new InvalidOperationException("Utility 类型列表只能在架构初始化前注册。");
            var seen = new HashSet<Type>(_container.GetRegisteredTypes());
            foreach (var type in utilityTypes)
            {
                if (type == null || !type.IsClass || type.IsAbstract || type.ContainsGenericParameters
                    || !typeof(IUtility).IsAssignableFrom(type) || type.GetConstructor(Type.EmptyTypes) == null)
                    throw new ArgumentException($"Utility 类型 {type?.FullName ?? "<null>"} 必须为实现 IUtility 的非抽象闭合类，且有 public 无参构造。", nameof(utilityTypes));
                if (!seen.Add(type)) throw new ArgumentException($"Utility 类型 {type.FullName} 重复注册。", nameof(utilityTypes));
            }
            var instances = new IUtility[utilityTypes.Length];
            for (var i = 0; i < utilityTypes.Length; i++)
            {
                try { instances[i] = (IUtility)Activator.CreateInstance(utilityTypes[i])!; }
                catch (Exception error)
                {
                    throw new InvalidOperationException($"构造 Utility {utilityTypes[i].FullName} 失败。", error);
                }
            }
            for (var i = 0; i < utilityTypes.Length; i++) RegisterUtility(utilityTypes[i], instances[i]);
        }

        public TUtility RegisterUtility<TUtility>(TUtility utility) where TUtility : IUtility
        {
            RegisterUtility(typeof(TUtility), utility);
            return utility;
        }

        public void RegisterUtility(Type registeredType, IUtility utility)
        {
            ValidateRegistration(registeredType, utility, "工具");
            _container.Register(registeredType, utility);
        }

        // ---- 获取 ----

        public TModule GetModule<TModule>() where TModule : class, IModule =>
            _container.Get<TModule>("模块");

        public TData GetData<TData>() where TData : class, IData =>
            _container.Get<TData>("数据");

        public TSystem GetSystem<TSystem>() where TSystem : class, ISystem =>
            _container.Get<TSystem>("系统");

        public TUtility GetUtility<TUtility>() where TUtility : class, IUtility =>
            _container.Get<TUtility>("工具");

        public object GetByType(Type type) => _container.GetByType(type);

        public IEnumerable<Type> GetRegisteredDataTypes() =>
            _container.GetRegisteredTypes().Where(t => typeof(IData).IsAssignableFrom(t));

        // ---- 命令与查询 ----

        public void SendCommand<TCommand>(TCommand command) where TCommand : ICommand
        {
            command.SetArchitecture(this);
            ExecuteCommand(command);
        }

        /// <summary>无参命令形态：每类型缓存一个实例（无参构造 = 设计上无携带状态，复用安全）——零分配。</summary>
        public void SendCommand<TCommand>() where TCommand : ICommand, new() =>
            SendCommand(CommandCache<TCommand>.Instance);

        public TResult SendCommand<TResult>(ICommand<TResult> command)
        {
            command.SetArchitecture(this);
            return ExecuteCommand(command);
        }

        public TResult SendQuery<TResult>(IQuery<TResult> query)
        {
            query.SetArchitecture(this);
            return DoQuery(query);
        }

        private static class CommandCache<T> where T : ICommand, new()
        {
            public static readonly T Instance = new T();
        }

        /// <summary>命令执行插桩点（日志/撤销栈等拦截可在子类覆盖）。</summary>
        protected virtual void ExecuteCommand(ICommand command) => command.Execute();

        /// <summary>带结果命令执行插桩点。</summary>
        protected virtual TResult ExecuteCommand<TResult>(ICommand<TResult> command) => command.Execute();

        /// <summary>查询执行插桩点。</summary>
        protected virtual TResult DoQuery<TResult>(IQuery<TResult> query) => query.Do();

        // ---- 事件 ----

        public void SendEvent<TEvent>() where TEvent : new() => _eventSystem.Send<TEvent>();

        public void SendEvent<TEvent>(TEvent e) => _eventSystem.Send(e);

        public IUnRegister RegisterEvent<TEvent>(Action<TEvent> onEvent) =>
            _eventSystem.Register(onEvent);

        public void UnRegisterEvent<TEvent>(Action<TEvent> onEvent) =>
            _eventSystem.UnRegister(onEvent);

        // ---- 生命周期 ----

        public void Initialize()
        {
            if (Initialized) return;
            // 先置位：初始化过程中后加入的对象走“注册即初始化”路径
            Initialized = true;

            foreach (var data in _datas)
            {
                if (data.Initialized) continue;
                data.Init();
                data.Initialized = true;
            }

            foreach (var system in _systems)
            {
                if (system.Initialized) continue;
                system.Init();
                system.Initialized = true;
            }

            foreach (var module in _modules)
            {
                if (module.Initialized) continue;
                module.Init();
                module.Initialized = true;
            }
        }

        public void Deinit()
        {
            OnDeinit();

            for (var i = _modules.Count - 1; i >= 0; i--)
            {
                var module = _modules[i];
                if (module.Initialized) module.Deinit();
                module.Initialized = false;
            }

            for (var i = _systems.Count - 1; i >= 0; i--)
            {
                var system = _systems[i];
                if (system.Initialized) system.Deinit();
                system.Initialized = false;
            }

            for (var i = _datas.Count - 1; i >= 0; i--)
            {
                var data = _datas[i];
                if (data.Initialized) data.Deinit();
                data.Initialized = false;
            }

            _modules.Clear();
            _systems.Clear();
            _datas.Clear();
            _container.Clear();

            if (Interface == this) Interface = null;
            Initialized = false;
        }

        /// <summary>反初始化钩子（先于各层注销执行）。</summary>
        protected virtual void OnDeinit() { }

        private static void ValidateRegistration(Type registeredType, object instance, string kind)
        {
            if (instance == null) throw new ArgumentNullException(nameof(instance));
            if (!registeredType.IsInstanceOfType(instance))
                throw new InvalidOperationException(
                    $"注册{kind}失败：实例类型 {instance.GetType().FullName} 不是注册键类型 {registeredType.FullName} 的实现。");
        }
    }
}
