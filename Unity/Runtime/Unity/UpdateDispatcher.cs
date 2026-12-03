using System;
using System.Collections.Generic;
using Korlo.Core;
using UnityEngine;

namespace Korlo.UnityGame
{
    /// <summary>
    /// 固定步长更新契约（Unity FixedUpdate 的适配层对应物）。
    /// 为什么放在适配层而不是核心：固定步长是物理引擎的概念，核心只抽象了帧更新
    /// （<see cref="IUpdate"/>）与后期更新（<see cref="ILateUpdate"/>）；把 FixedUpdate 塞进核心等于让
    /// 核心认识物理步长，破坏引擎无关性。需要物理步长的玩法脚本实现本接口即可，同样经
    /// <see cref="TickExtensions.RegisterTick"/> 注册。
    /// <para>注意：Unity 的 <c>FixedUpdate</c> 一帧可能调用零次或多次，不要在 OnFixedUpdate 里做与帧同步的表现。</para>
    /// </summary>
    public interface IFixedUpdate : ITick
    {
        /// <summary>固定步长更新（delta 单位秒，即 <c>Time.fixedDeltaTime</c>）。</summary>
        void OnFixedUpdate(double fixedDelta);
    }

    /// <summary>
    /// 更新分发组件（对应 Godot 适配层的 UpdateDispatcherNode）：
    /// 把 Unity 的 <c>Update / LateUpdate / FixedUpdate</c> 汇聚成三次合并委托调用交付给注册的
    /// <see cref="ITick"/> 实现——逐帧不遍历列表，注册/注销时才改列表与委托。
    /// <para>为什么不直接让每个脚本各自写 Update：分发点只有一个，顺序可推理（注册顺序），
    /// 也能统一替换时间源；核心的 tick 契约本来就是「引擎适配层把 delta 喂进来」。</para>
    /// <para>场景里放一个即可（放在装配入口子树下）。重复放置时先到者生效、后者自我停用并告警。</para>
    /// </summary>
    /// <remarks>未在 Unity Editor 内运行验证（见交付说明）。</remarks>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(DispatcherExecutionOrder)]
    public class UpdateDispatcher : MonoBehaviour
    {
        /// <summary>
        /// 脚本执行顺序。为什么必须早于装配入口（<see cref="ArchitectureBootstrap.BootstrapExecutionOrder"/>）：
        /// 系统的 <c>OnInit</c> 发生在装配入口的 <c>Awake</c> 里，如果那时本组件的 <c>Awake</c> 还没跑，
        /// <see cref="Instance"/> 就是 null，注册 tick 会得到「场景没有分发组件」的假告警。
        /// </summary>
        public const int DispatcherExecutionOrder = -10100;

        /// <summary>当前场景的更新分发实例（<c>Awake</c> 置位、销毁时清除）。</summary>
        public static UpdateDispatcher? Instance { get; private set; }

        private readonly List<IUpdate> _updates = new();
        private readonly List<ILateUpdate> _lateUpdates = new();
        private readonly List<IFixedUpdate> _fixedUpdates = new();

        private Action<double>? _mergedUpdate;
        private Action<double>? _mergedLateUpdate;
        private Action<double>? _mergedFixedUpdate;

        /// <summary>已注册的更新对象数量（联调观测用）。</summary>
        public int RegisteredCount => _updates.Count + _lateUpdates.Count + _fixedUpdates.Count;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                KorloLog.Error(
                    "[UpdateDispatcher] 场景中已存在更新分发节点——本组件已停用以免两处分发；请只保留一个。");
                enabled = false;
                return;
            }

            Instance = this;
        }

        /// <summary>注册逐帧驱动。按实现的接口分别挂到 Update / LateUpdate / FixedUpdate 三路，重复注册忽略。</summary>
        public void Register(ITick tickObject)
        {
            if (tickObject == null) return;

            if (tickObject is IUpdate update && !ContainsReference(_updates, update))
            {
                _updates.Add(update);
                _mergedUpdate += update.OnUpdate;
            }

            if (tickObject is ILateUpdate lateUpdate && !ContainsReference(_lateUpdates, lateUpdate))
            {
                _lateUpdates.Add(lateUpdate);
                _mergedLateUpdate += lateUpdate.OnLateUpdate;
            }

            if (tickObject is IFixedUpdate fixedUpdate && !ContainsReference(_fixedUpdates, fixedUpdate))
            {
                _fixedUpdates.Add(fixedUpdate);
                _mergedFixedUpdate += fixedUpdate.OnFixedUpdate;
            }
        }

        /// <summary>注销逐帧驱动（对象的 MonoBehaviour 销毁前调用；未注册时忽略）。</summary>
        public void Unregister(ITick tickObject)
        {
            if (tickObject == null) return;

            if (tickObject is IUpdate update && RemoveReference(_updates, update))
                _mergedUpdate -= update.OnUpdate;

            if (tickObject is ILateUpdate lateUpdate && RemoveReference(_lateUpdates, lateUpdate))
                _mergedLateUpdate -= lateUpdate.OnLateUpdate;

            if (tickObject is IFixedUpdate fixedUpdate && RemoveReference(_fixedUpdates, fixedUpdate))
                _mergedFixedUpdate -= fixedUpdate.OnFixedUpdate;
        }

        private void Update() => _mergedUpdate?.Invoke(Time.deltaTime);

        private void LateUpdate() => _mergedLateUpdate?.Invoke(Time.deltaTime);

        private void FixedUpdate() => _mergedFixedUpdate?.Invoke(Time.fixedDeltaTime);

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;

            _updates.Clear();
            _lateUpdates.Clear();
            _fixedUpdates.Clear();
            _mergedUpdate = null;
            _mergedLateUpdate = null;
            _mergedFixedUpdate = null;
        }

        // 用 ReferenceEquals 而不是 List.Contains：UnityEngine.Object 重载了 ==，
        // 已销毁对象在相等判断里会表现得像 null，容器语义会因此变得难以预料。
        private static bool ContainsReference<T>(List<T> list, T item)
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (ReferenceEquals(list[i], item)) return true;
            }

            return false;
        }

        private static bool RemoveReference<T>(List<T> list, T item)
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (!ReferenceEquals(list[i], item)) continue;
                list.RemoveAt(i);
                return true;
            }

            return false;
        }
    }

    /// <summary>tick 对象的注册扩展：任何 <see cref="ITick"/> 实现都可经此接入场景分发。</summary>
    public static class TickExtensions
    {
        /// <summary>
        /// 注册到场景更新分发组件。场景没有分发组件时告警而不是静默忽略——
        /// 逐帧逻辑失效却毫无症状是最难查的一类问题。
        /// </summary>
        /// <example>
        /// <code>
        /// private void OnEnable() => this.RegisterTick();
        /// private void OnDisable() => this.UnregisterTick();
        /// </code>
        /// </example>
        public static void RegisterTick(this ITick tickObject)
        {
            var dispatcher = UpdateDispatcher.Instance;
            if (dispatcher == null)
            {
                KorloLog.Warning(
                    $"[UpdateDispatcher] {tickObject.GetType().Name} 注册更新失败：场景中没有 UpdateDispatcher"
                    + "（在装配入口子树下放一个即可）。");
                return;
            }

            dispatcher.Register(tickObject);
        }

        /// <summary>从场景更新分发组件注销（组件销毁 / 场景卸载时调用；无分发组件时忽略）。</summary>
        public static void UnregisterTick(this ITick tickObject) =>
            UpdateDispatcher.Instance?.Unregister(tickObject);
    }
}
