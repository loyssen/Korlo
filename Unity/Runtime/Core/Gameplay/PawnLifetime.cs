using System.Collections.Generic;
using System;
namespace Korlo.Core
{

    /// <summary>单次出场的代次、反馈去重与订阅清理；回收只失效，不补发未到达的反馈。</summary>
    public sealed class PawnLifetime
    {
        private readonly HashSet<int> _triggered = new();
        private readonly List<IUnRegister> _subscriptions = new();
        /// <summary>当前出场代次；延迟操作创建时捕获，回调时原样传回。</summary>
        public ulong Version { get; private set; }
        /// <summary>当前是否处于出场周期。</summary>
        public bool IsActive { get; private set; }

        /// <summary>开始一次出场，拒绝重复激活。</summary>
        public void Begin()
        {
            if (IsActive) throw new InvalidOperationException("实体已在场，不能重复租出。");
            Version = checked(Version + 1);
            _triggered.Clear();
            IsActive = true;
        }

        /// <summary>时机真正到达时调用；同代次同编号只允许一次，旧回调或回收后返回 false。</summary>
        public bool TryTrigger(ulong version, int moment) =>
            IsActive && version == Version && _triggered.Add(moment);

        /// <summary>登记本次出场的订阅；回收时注销。非出场状态拒绝并立即注销。</summary>
        public void Track(IUnRegister subscription)
        {
            if (subscription == null) throw new ArgumentNullException(nameof(subscription));
            if (!IsActive)
            {
                subscription.UnRegister();
                throw new InvalidOperationException("只能在实体出场期间登记订阅。");
            }
            _subscriptions.Add(subscription);
        }

        /// <summary>结束出场，先失效所有反馈，再注销全部订阅；重复调用无副作用。</summary>
        public void End()
        {
            IsActive = false;
            List<Exception>? errors = null;
            foreach (var subscription in _subscriptions)
            {
                try { subscription.UnRegister(); }
                catch (Exception error) { (errors ??= new()).Add(error); }
            }
            _subscriptions.Clear();
            if (errors != null) throw new AggregateException("实体出场订阅清理失败。", errors);
        }
    }
}
