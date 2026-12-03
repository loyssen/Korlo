using Korlo.Core;

namespace Korlo.Samples.MinimalDemo
{
    /// <summary>
    /// 加一命令：表现层改状态的唯一通道（`按钮被按下` 是引擎的事，`计数 +1` 是业务的事，
    /// 两者在表现层的关口翻译一次）。
    /// </summary>
    public sealed class IncrementCountCommand : AbstractCommand
    {
        protected override void OnExecute()
        {
            var data = this.GetData<CounterData>();
            var count = data.Add();

            // 业务侧通知：状态变完再发事件（绑定属性管表现，事件管业务逻辑消费）
            this.SendEvent(new CounterChangedEvent(count));
        }
    }
}
