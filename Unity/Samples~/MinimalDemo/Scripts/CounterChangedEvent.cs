using Korlo.Core;

namespace Korlo.Samples.MinimalDemo
{
    /// <summary>
    /// 计数变化事件（业务侧通知）。为什么是 struct：核心的事件总线支持值类型事件，
    /// 不携带引用时零分配——示例虽小，写法按正式项目的纪律来。
    /// </summary>
    public readonly struct CounterChangedEvent
    {
        /// <summary>变化后的计数。</summary>
        public readonly int Count;

        public CounterChangedEvent(int count) => Count = count;
    }
}
