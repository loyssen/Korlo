using Korlo.Core;
using Korlo.UnityGame;

namespace Korlo.Samples.MinimalDemo
{
    /// <summary>
    /// 示例系统：订阅计数的业务通知，并演示逐帧驱动接入（<see cref="IUpdate"/> 经场景更新分发组件汇聚）。
    /// <para>
    /// 订阅在 <see cref="OnInit"/>、逐帧注册也在 <see cref="OnInit"/>，两者都在 <see cref="OnDeinit"/> 收尾：
    /// OnInit 是「架构已装配完成」的第一个安全时机（数据层已就绪），比 MonoBehaviour 的 OnEnable 更可靠。
    /// </para>
    /// </summary>
    public sealed class CounterSystem : SystemBase, IUpdate
    {
        private double _elapsedSeconds;

        protected override void OnInit()
        {
            // 委托不随 GameObject 消失而断开，订阅一律挂钩销毁时机
            this.RegisterEvent<CounterChangedEvent>(OnCounterChanged).UnRegisterWhenDestroyed(this);

            // 逐帧驱动不在 Unity 的 Update 里自己跑，注册进场景分发组件（顺序可推理、时间源统一）
            this.RegisterTick();

            KorloLog.Info($"[MinimalDemo] CounterSystem 就绪：已订阅计数事件，逐帧驱动已注册（{GetType().Name}）");
        }

        protected override void OnDeinit()
        {
            this.UnregisterTick();
            KorloLog.Info($"[MinimalDemo] CounterSystem 注销（累计运行 {_elapsedSeconds:F1} 秒）");
        }

        private static void OnCounterChanged(CounterChangedEvent changed) =>
            KorloLog.Info($"[MinimalDemo] 计数变为 {changed.Count}");
        /// <summary>逐帧回调（delta 单位秒，由适配层从 Time.deltaTime 喂入）。</summary>
        void IUpdate.OnUpdate(double delta) => _elapsedSeconds += delta;
    }
}
