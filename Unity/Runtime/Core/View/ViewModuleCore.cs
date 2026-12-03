using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>视图契约：视觉模块区域扫描注册，经注册表管理开合生命周期（对应 Unity 版 ViewBase）。</summary>
    public interface IView
    {
        /// <summary>开合状态（注册表管理的唯一事实；适配层联动 Visible）。</summary>
        bool IsOpenState { get; set; }

        /// <summary>所属玩家区（0 = Global，N = P N 区）。</summary>
        int PlayerId { get; set; }

        /// <summary>关闭 → 打开。</summary>
        void OnOpen();

        /// <summary>打开 → 再打开（已开视图的重复 Open）。</summary>
        void OnShow();

        /// <summary>打开 → 关闭。</summary>
        void OnClose();

        /// <summary>关闭 → 再关闭（已关视图的重复 Close）。</summary>
        void OnHide();
    }

    /// <summary>
    /// 视觉模块逻辑核（ViewModuleNode 与未来其他宿主共用）：视图登记与开合生命周期管理——
    /// 全局视图按类型键，玩家视图按 (类型, 玩家) 双键；
    /// 生命周期语义（Unity 版对齐）：Closed→Open 走 OnOpen；Open→Open 走 OnShow；
    /// Open→Close 走 OnClose；Closed→Close 走 OnHide。
    /// </summary>
    public class ViewModuleCore
    {
        private readonly Dictionary<Type, IView> _globalViews = new();
        private readonly Dictionary<(Type, int), IView> _playerViews = new();

        public void Register(IView view)
        {
            if (view.PlayerId == 0)
                _globalViews[view.GetType()] = view;
            else
                _playerViews[(view.GetType(), view.PlayerId)] = view;
        }

        public IView? Open(Type type, int playerId = 0)
        {
            var view = Resolve(type, playerId);
            if (view == null) return null;

            if (!view.IsOpenState)
            {
                view.IsOpenState = true;
                view.OnOpen();
            }
            else
            {
                view.OnShow();
            }

            return view;
        }

        public void Close(Type type, int playerId = 0)
        {
            var view = Resolve(type, playerId);
            if (view == null) return;

            if (view.IsOpenState)
            {
                view.IsOpenState = false;
                view.OnClose();
            }
            else
            {
                view.OnHide();
            }
        }

        public IView? Get(Type type, int playerId = 0) => Resolve(type, playerId);

        public bool IsOpen(Type type, int playerId = 0) =>
            Resolve(type, playerId) is { IsOpenState: true };

        private IView? Resolve(Type type, int playerId)
        {
            if (playerId == 0)
            {
                if (_globalViews.TryGetValue(type, out var view)) return view;
            }
            else if (_playerViews.TryGetValue((type, playerId), out var playerView))
            {
                return playerView;
            }

            KorloLog.Error($"[ViewModuleCore] {(playerId == 0 ? "全局" : $"玩家 {playerId} 的")}视图 {type.Name} 未注册");
            return null;
        }
    }

    /// <summary>队列特效契约：经特效队列按序播放（前一结束出队下一个；对应 Unity 版 Effect 队列面）。</summary>
    public interface IQueuedEffect
    {
        /// <summary>池化出场代次；非池化实现默认为零。</summary>
        ulong PlaybackVersion => 0;
        /// <summary>是否已取消出场；取消后队列丢弃，不补发反馈。</summary>
        bool IsEffectCancelled => false;
        /// <summary>资源就绪可播。</summary>
        bool IsEffectReady { get; }

        /// <summary>播放已结束。</summary>
        bool IsEffectEnded { get; }

        /// <summary>开始播放（队列在 Ready 时调用一次）。</summary>
        void Play();

        /// <summary>队列控制显隐（入队隐藏、播放显示）。</summary>
        void SetActive(bool active);
    }

    /// <summary>
    /// 特效队列：按序播放（同一时刻只播队首；前一个结束出队下一个）——
    /// 奖励演出不并发的载体（对应 Unity 版 ViewModule 的 Effect 队列）。
    /// </summary>
    public class EffectQueue
    {
        private readonly Queue<(IQueuedEffect Effect, ulong Version)> _queue = new();
        private IQueuedEffect? _playing;

        public int Count => _queue.Count;

        /// <summary>入队（立即隐藏，等待轮到）。</summary>
        public void Enqueue(IQueuedEffect effect)
        {
            effect.SetActive(false);
            _queue.Enqueue((effect, effect.PlaybackVersion));
        }

        /// <summary>
        /// 逐帧驱动：队首只播一次（播过即进入"播完等结束"态——每帧重复 Play 会把
        /// 特效计时反复清零导致永不结束、队列死锁）；结束则出队，下一个再播。
        /// </summary>
        public void Tick()
        {
            if (!_queue.TryPeek(out var entry))
            {
                _playing = null;
                return;
            }

            var effect = entry.Effect;
            if (effect.PlaybackVersion != entry.Version || effect.IsEffectCancelled)
            {
                _queue.Dequeue();
                _playing = null;
                return;
            }

            if (ReferenceEquals(_playing, effect))
            {
                // 播放中：等结束出队（null 判定兜底——特效被外部释放）
                if (effect == null || effect.IsEffectEnded)
                {
                    _queue.Dequeue();
                    _playing = null;
                }

                return;
            }

            // 新队首：未播先过时（池复用未重置等）直接丢弃；就绪则显示并开始播放（一次）
            if (effect == null || effect.IsEffectEnded)
            {
                _queue.Dequeue();
                return;
            }

            if (effect.IsEffectReady)
            {
                effect.SetActive(true);
                effect.Play();
                _playing = effect;
            }
        }

        public void Clear()
        {
            _queue.Clear();
            _playing = null;
        }
    }
}
