using Korlo.Core;

namespace Korlo.Samples.MinimalDemo
{
    /// <summary>
    /// 示例数据层：一个带上限的计数器。
    /// <para>
    /// 用 <see cref="BindableProperty{T}"/> 而不是自己造事件：状态变更通知表现层是核心的推荐载体
    /// （赋值与通知合一，值相等不重复触发）。写入只经 <see cref="Add"/> / <see cref="Reset"/>，
    /// 由命令调用——表现层不得直改数据。
    /// </para>
    /// </summary>
    public sealed class CounterData : AbstractData
    {
        private int _maxCount = int.MaxValue;

        /// <summary>当前计数（表现层订阅它做显示）。</summary>
        public BindableProperty<int> Count { get; } = new BindableProperty<int>(0);

        /// <summary>计数上限（来自 GameParams，装载后只读）。</summary>
        public int MaxCount => _maxCount;

        /// <summary>是否已达上限。</summary>
        public bool IsAtMax => Count.Value >= _maxCount;

        protected override void OnInit()
        {
            // 参数只在这里读一次并复制：运行期变化走实例数据，不回读参数表
            _maxCount = this.GetUtility<GameParams>().Get<int>("MaxCount");
        }

        /// <summary>计数 +1；已到上限则原值返回（调用方据 <see cref="IsAtMax"/> 决定反馈）。</summary>
        /// <returns>变化后的计数</returns>
        public int Add()
        {
            if (!IsAtMax) Count.Value += 1;
            return Count.Value;
        }

        /// <summary>计数归零。</summary>
        public void Reset() => Count.Value = 0;
    }
}
