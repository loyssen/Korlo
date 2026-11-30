using System;
using Korlo.Core;
using UnityEngine;

namespace Korlo.Unity
{
    /// <summary>
    /// 表现层组件基类（对应核心的 <see cref="IController"/>，也对应 Godot 适配层的 ControllerNode）。
    /// 玩法脚本继承它即可收发 Command/Query/Event、订阅架构事件并获取 Module/System/Data/Utility——
    /// 全部是转发，核心 API 一个字没改。
    /// <para>
    /// 架构引用取自全局访问点 <see cref="Korlo.Core.Architecture.Interface"/>（由
    /// <see cref="ArchitectureBootstrap"/> 装配时赋值、销毁时清空）：未接线时抛异常而不是返回 null，
    /// 让「忘了放装配入口」立刻暴露。
    /// </para>
    /// <para>
    /// 纪律提醒（核心的分层规则在这里照旧成立）：改状态走 <see cref="SendCommand{TCommand}(TCommand)"/>，
    /// 读状态走 <see cref="SendQuery{TResult}"/>；事件订阅请用
    /// <see cref="UnRegisterExtensions.UnRegisterWhenDestroyed(IUnRegister, Component)"/> 挂到销毁时机，
    /// 否则 C# 委托不会随 GameObject 消失而断开。
    /// </para>
    /// </summary>
    /// <remarks>未在 Unity Editor 内运行验证（见交付说明）。</remarks>
    public class ControllerNode : MonoBehaviour, IController
    {
        /// <summary>
        /// 取本场景的架构实例；未装配时抛异常（说明该场景缺 <see cref="ArchitectureBootstrap"/>，
        /// 或本组件在装配前就被调用）。
        /// </summary>
        public IArchitecture GetArchitecture() =>
            Korlo.Core.Architecture.Interface
            ?? throw new InvalidOperationException(
                $"[{GetType().Name}] Architecture.Interface 未赋值——场景中需要 ArchitectureBootstrap 先完成装配。");

        /// <summary>本场景的架构实例（等价于 <see cref="GetArchitecture"/>，给不想写方法调用的子类用）。</summary>
        protected IArchitecture Architecture => GetArchitecture();

        // ---- 获取（上层可以直取下层，下层不可反向获取上层） ----

        /// <summary>获取已注册模块（未注册时核心抛带提示的异常）。</summary>
        protected TModule GetModule<TModule>() where TModule : class, IModule => Architecture.GetModule<TModule>();

        /// <summary>获取已注册系统。</summary>
        protected TSystem GetSystem<TSystem>() where TSystem : class, ISystem => Architecture.GetSystem<TSystem>();

        /// <summary>获取已注册数据。</summary>
        protected TData GetData<TData>() where TData : class, IData => Architecture.GetData<TData>();

        /// <summary>获取已注册工具（如 <c>GetUtility&lt;GameParams&gt;()</c>）。</summary>
        protected TUtility GetUtility<TUtility>() where TUtility : class, IUtility => Architecture.GetUtility<TUtility>();

        // ---- 命令与查询 ----

        /// <summary>发送命令（状态变更的唯一通道；命令对象不自带状态）。</summary>
        protected void SendCommand<TCommand>(TCommand command) where TCommand : ICommand =>
            Architecture.SendCommand(command);

        /// <summary>发送无参命令（核心按类型缓存实例，零分配）。</summary>
        protected void SendCommand<TCommand>() where TCommand : ICommand, new() =>
            Architecture.SendCommand<TCommand>();

        /// <summary>发送带返回值的命令。</summary>
        protected TResult SendCommand<TResult>(ICommand<TResult> command) =>
            Architecture.SendCommand(command);

        /// <summary>发送只读查询（查询不得改状态）。</summary>
        protected TResult SendQuery<TResult>(IQuery<TResult> query) => Architecture.SendQuery(query);

        // ---- 事件 ----

        /// <summary>发送无参事件（事件不携带数据的场合，零分配）。</summary>
        protected void SendEvent<TEvent>() where TEvent : new() => Architecture.SendEvent<TEvent>();

        /// <summary>发送事件。</summary>
        protected void SendEvent<TEvent>(TEvent e) => Architecture.SendEvent(e);

        /// <summary>
        /// 订阅架构事件。返回的注销句柄务必处理掉，推荐写成
        /// <c>RegisterEvent&lt;T&gt;(OnT).UnRegisterWhenDestroyed(this);</c>。
        /// </summary>
        protected IUnRegister RegisterEvent<TEvent>(Action<TEvent> onEvent) => Architecture.RegisterEvent(onEvent);

        /// <summary>取消订阅架构事件。</summary>
        protected void UnRegisterEvent<TEvent>(Action<TEvent> onEvent) => Architecture.UnRegisterEvent(onEvent);
    }
}
