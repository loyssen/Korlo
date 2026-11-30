using System;
namespace Korlo.Core
{

    /// <summary>
    /// 视觉模块基类（纯 C# 形态）——视图登记/开合 + 特效队列，对标 KFramework 的 ViewModule。
    /// 视图分配与开合语义在 <see cref="ViewModuleCore"/>（与适配层节点形态共用同一逻辑核），
    /// 特效顺序播放语义在 <see cref="EffectQueue"/>；本类只做模块宿主与统一入口。
    /// </summary>
    public abstract class ViewModuleBase : ModuleBase
    {
        private readonly ViewModuleCore _views = new();
        private readonly EffectQueue _effects = new();

        /// <summary>登记视图（适配层在扫描/装配时按区域喂入）。重复登记按类型覆盖。</summary>
        public void Register(IView view) => _views.Register(view);

        /// <summary>打开视图（已开走 OnShow）。未注册报错并返回 null。</summary>
        public IView? Open(Type viewType, int playerId = 0) => _views.Open(viewType, playerId);

        /// <summary>关闭视图（已关走 OnHide）。</summary>
        public void Close(Type viewType, int playerId = 0) => _views.Close(viewType, playerId);

        /// <summary>取已登记视图（不改变开合状态）。</summary>
        public IView? Get(Type viewType, int playerId = 0) => _views.Get(viewType, playerId);

        /// <summary>视图是否处于打开状态。</summary>
        public bool IsOpen(Type viewType, int playerId = 0) => _views.IsOpen(viewType, playerId);

        /// <summary>特效入队（立即隐藏，等轮到再播）。</summary>
        public void EnqueueEffect(IQueuedEffect effect) => _effects.Enqueue(effect);

        /// <summary>逐帧驱动特效队列（适配层在 Update 里调用）。</summary>
        public void TickEffects() => _effects.Tick();

        /// <summary>队列中待播特效数（调试观测）。</summary>
        public int PendingEffects => _effects.Count;
    }
}
