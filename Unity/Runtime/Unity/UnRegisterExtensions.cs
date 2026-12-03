using System;
using System.Collections.Generic;
using Korlo.Core;
using UnityEngine;

namespace Korlo.UnityGame
{
    /// <summary>
    /// 架构事件注销句柄的 GameObject 生命周期扩展。
    /// 为什么需要：C# 委托不随 GameObject 销毁自动断开（这是引擎白送给脚本语言的账），
    /// 组件被销毁后事件仍会回调到死对象上。Unity 里也没有「即将销毁」事件可订阅，
    /// 因此这里挂一个极薄的销毁通知组件，把注销动作绑到同一个 GameObject 的 OnDestroy 上。
    /// </summary>
    /// <example>
    /// <code>
    /// private void Start()
    /// {
    ///     RegisterEvent&lt;ScoreChangedEvent&gt;(OnScoreChanged).UnRegisterWhenDestroyed(this);
    /// }
    /// </code>
    /// </example>
    public static class UnRegisterExtensions
    {
        /// <summary>组件所在 GameObject 销毁时自动注销。</summary>
        public static IUnRegister UnRegisterWhenDestroyed(this IUnRegister unRegister, Component owner) =>
            Attach(unRegister, owner != null ? owner.gameObject : throw new ArgumentNullException(nameof(owner)));

        /// <summary>指定 GameObject 销毁时自动注销。</summary>
        public static IUnRegister UnRegisterWhenDestroyed(this IUnRegister unRegister, GameObject owner) =>
            Attach(unRegister, owner != null ? owner : throw new ArgumentNullException(nameof(owner)));

        private static IUnRegister Attach(IUnRegister unRegister, GameObject owner)
        {
            // 每个 GameObject 只挂一个通知器，多个订阅共用同一份销毁回调
            var notifier = owner.GetComponent<DestroyNotifier>();
            if (notifier == null) notifier = owner.AddComponent<DestroyNotifier>();
            notifier.Attach(unRegister);
            return unRegister;
        }
    }

    /// <summary>
    /// 销毁通知器（内部实现细节）：把登记过的注销句柄在 OnDestroy 时统一执行。
    /// 运行时按需添加，不暴露给游戏代码。
    /// </summary>
    internal sealed class DestroyNotifier : MonoBehaviour
    {
        private readonly List<IUnRegister> _pending = new();

        internal void Attach(IUnRegister unRegister)
        {
            if (unRegister == null) return;
            _pending.Add(unRegister);
        }

        private void OnDestroy()
        {
            for (var i = 0; i < _pending.Count; i++)
            {
                try
                {
                    _pending[i].UnRegister();
                }
                catch (Exception error)
                {
                    // 销毁期异常不该阻断其余注销；核心的注销本身是幂等的
                    KorloLog.Error($"[DestroyNotifier] 注销事件订阅失败：{error.Message}");
                }
            }

            _pending.Clear();
        }
    }
}
