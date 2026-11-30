using System;
using System.Collections.Generic;
using Korlo.Core;
using UnityEngine;

namespace Korlo.Unity
{
    /// <summary>
    /// 模块层组件基类（对应核心的 <see cref="ModuleBase"/>，也对应 Godot 适配层的 ModuleNode）。
    /// 挂进场景、由 <see cref="ArchitectureBootstrap"/> 的显式列表注册进架构；
    /// 架构 <see cref="IArchitecture.Initialize"/> 时，本模块按声明的系统顺序把子级系统逐个注册进架构
    /// （注册即初始化），全部就绪后再执行 <see cref="OnInit"/>。
    /// <para>为什么子级系统是显式列表而不是扫子节点：注册顺序即事实、未启用对象不会被悄悄拉进架构，
    /// 编辑期工具还能顺着列表反查「场景里哪个系统没被任何模块认领」。</para>
    /// <para>一个模块实例只能挂到一个装配入口、一个系统实例只能属于一个模块——重复注册由核心容器抛异常（不静默覆盖）。</para>
    /// </summary>
    /// <remarks>未在 Unity Editor 内运行验证（见交付说明）。</remarks>
    public class ModuleNode : MonoBehaviour, IModule
    {
        [Tooltip("本模块的子级系统，按列表顺序注册（先注册者先初始化）。留空表示本模块没有系统。")]
        [SerializeField]
        private SystemNode[] _systems = Array.Empty<SystemNode>();

        private readonly List<ISystem> _codeSystems = new();
        private IArchitecture? _architecture;
        private List<ISystem>? _childSystems;

        /// <summary>是否已被架构初始化（核心编排调用 Init 后置位）。</summary>
        public bool Initialized { get; set; }

        /// <summary>所属架构（注册进架构后可取；未注册为 null）。</summary>
        protected IArchitecture? Architecture => _architecture;

        /// <summary>
        /// 子级系统清单（只读）。注册顺序 = 序列化列表顺序 + 代码 AddSystem 的顺序；
        /// 在 <see cref="OnBeforeRegisterChildren"/> 里可用来做分配编排。
        /// </summary>
        protected IReadOnlyList<ISystem> ChildSystems
        {
            get
            {
                if (_childSystems == null)
                {
                    var built = new List<ISystem>(_systems.Length + _codeSystems.Count);
                    for (var i = 0; i < _systems.Length; i++)
                    {
                        var system = _systems[i];
                        if (system == null)
                            throw new InvalidOperationException(
                                $"[{GetType().Name}] 子级系统列表含空槽位——请在 Inspector 补齐引用或删除该条目。");
                        built.Add(system);
                    }

                    built.AddRange(_codeSystems);
                    _childSystems = built;
                }

                return _childSystems;
            }
        }

        /// <summary>
        /// 加入子级系统（代码装配用，须在架构 Initialize 之前调用——例如装配入口的 ConfigureArchitecture）。
        /// 在模块已注册后再调用不会生效，因为子级系统注册只发生一次。
        /// </summary>
        public void AddSystem(ISystem system)
        {
            if (system == null) throw new ArgumentNullException(nameof(system));
            if (Initialized)
                throw new InvalidOperationException(
                    $"[{GetType().Name}] 模块已初始化，不能再追加子级系统（子级系统在 Init 时一次性注册）。");
            if (_childSystems != null)
                throw new InvalidOperationException(
                    $"[{GetType().Name}] 子级系统清单已定稿，不能再追加（须在首次读取 ChildSystems 之前加入）。");

            _codeSystems.Add(system);
        }

        IArchitecture IBelongToArchitecture.GetArchitecture() =>
            _architecture ?? throw new InvalidOperationException(
                $"[{GetType().Name}] 模块尚未注册到架构——须由 ArchitectureBootstrap 的模块列表收集。");

        void ICanSetArchitecture.SetArchitecture(IArchitecture architecture) => _architecture = architecture;

        void IInitializable.Init()
        {
            var architecture = ((IBelongToArchitecture)this).GetArchitecture();

            // 子级系统注册前的编排点：需要在其 OnInit 前把数据/视图备好的模块在这里做
            // （核心 GameplayModuleCore 的灌装+分配就是挂在这个时机）
            OnBeforeRegisterChildren(architecture);

            var systems = ChildSystems;
            for (var i = 0; i < systems.Count; i++)
            {
                var system = systems[i];
                // 以运行时类型为键注册，注册即初始化（此时架构已处于初始化态）
                architecture.RegisterSystem(system.GetType(), system);
            }

            OnInit();
        }

        void IInitializable.Deinit() => OnDeinit();

        /// <summary>
        /// 子级系统注册前的编排点（默认空）。此时系统已收集但尚未注册进架构（其 OnInit 还没跑），
        /// 需要为子系统准备数据/视图的模块在此完成——与核心 <see cref="ModuleBase"/> 的时机语义一致。
        /// </summary>
        protected virtual void OnBeforeRegisterChildren(IArchitecture architecture)
        {
        }

        /// <summary>子级系统全部就绪后的模块初始化入口（对应核心 ModuleBase.OnInit）。</summary>
        protected virtual void OnInit()
        {
        }

        /// <summary>模块注销入口（架构 Deinit 链，逆序调用）。</summary>
        protected virtual void OnDeinit()
        {
        }
    }
}
