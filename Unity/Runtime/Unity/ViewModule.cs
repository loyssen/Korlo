using System;
using System.Collections.Generic;
using Korlo.Core;
using UnityEngine;

namespace Korlo.UnityGame
{
    /// <summary>
    /// 视觉模块组件（对应核心 <see cref="ViewModuleBase"/>，即 KFramework 的 ViewModule）。
    /// 负责视图登记/开合与特效顺序播放；UI 区域扫描由场景显式列表表达（不靠运行期反射找对象）。
    /// </summary>
    public class ViewModule : Module
    {
        [Tooltip("场景里实现 IView 的组件，按列表登记（顺序不参与语义）")]
        [SerializeField]
        private MonoBehaviour[] _views = Array.Empty<MonoBehaviour>();

        private readonly ViewModuleCore _viewsCore = new();
        private readonly EffectQueue _effects = new();

        /// <summary>已入队待播特效数（调试观测）。</summary>
        public int PendingEffects => _effects.Count;

        protected override void OnInit()
        {
            for (var i = 0; i < _views.Length; i++)
            {
                if (_views[i] is IView view)
                {
                    _viewsCore.Register(view);
                    continue;
                }

                throw new InvalidOperationException(
                    $"[{GetType().Name}] 第 {i + 1} 个视图槽位没有实现 IView——检查 Inspector 引用。");
            }

            base.OnInit();
        }

        /// <summary>登记视图（代码装配用）。</summary>
        public void Register(IView view) => _viewsCore.Register(view);

        /// <summary>打开视图（已开走 OnShow）。</summary>
        public IView? Open(Type viewType, int playerId = 0) => _viewsCore.Open(viewType, playerId);

        /// <summary>关闭视图（已关走 OnHide）。</summary>
        public void Close(Type viewType, int playerId = 0) => _viewsCore.Close(viewType, playerId);

        /// <summary>取已登记视图（不改变开合状态）。</summary>
        public IView? Get(Type viewType, int playerId = 0) => _viewsCore.Get(viewType, playerId);

        /// <summary>特效入队（立即隐藏，等轮到再播）。</summary>
        public void EnqueueEffect(IQueuedEffect effect) => _effects.Enqueue(effect);

        private void Update() => _effects.Tick();
    }
}
