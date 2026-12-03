using System;
using Korlo.Core;
using UnityEngine;

namespace Korlo.UnityGame
{
    /// <summary>
    /// 系统层组件基类（对应核心的 <see cref="AbstractSystem"/>，也对应 Godot 适配层的 SystemBase）。
    /// 挂在模块声明的子级系统列表里，随模块初始化注册进架构——<see cref="OnInit"/> 在架构编排时触发，
    /// 此时数据层已就绪（核心的「数据先行」硬约定）。
    /// <para>系统属于哪个模块由「谁把它列进自己的系统列表」表达；不需要引擎生命周期时，
    /// 用核心的 <see cref="AbstractSystem"/> 纯 C# 形态更轻（无 GameObject 开销）。</para>
    /// </summary>
    /// <remarks>未在 Unity Editor 内运行验证（见交付说明）。</remarks>
    public class SystemBase : MonoBehaviour, ISystem
    {
        private IArchitecture? _architecture;

        /// <summary>是否已被架构初始化（核心编排调用 Init 后置位）。</summary>
        public bool Initialized { get; set; }

        /// <summary>所属架构（注册进架构后可取；未注册为 null）。</summary>
        protected IArchitecture? Architecture => _architecture;

        IArchitecture IBelongToArchitecture.GetArchitecture() =>
            _architecture ?? throw new InvalidOperationException(
                $"[{GetType().Name}] 系统尚未注册到架构——须挂在模块的子级系统列表里由模块收集注册。");

        void ICanSetArchitecture.SetArchitecture(IArchitecture architecture) => _architecture = architecture;

        void IInitializable.Init() => OnInit();

        void IInitializable.Deinit() => OnDeinit();

        /// <summary>系统初始化（注册进架构时触发，数据层已就绪）。</summary>
        protected virtual void OnInit()
        {
        }

        /// <summary>系统注销入口（架构 Deinit 链，逆序调用）。</summary>
        protected virtual void OnDeinit()
        {
        }
    }
}
