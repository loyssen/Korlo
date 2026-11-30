using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>
    /// 可池化的玩法实体契约（Pawn / Character / Effect 的共同面）。
    /// 出场与回收钩子由 <see cref="PawnModuleCore"/> 在租借/归还的边界上调用；
    /// 代次与订阅清理交给 <see cref="PawnLifetime"/>（回收只失效，不补发未到达的反馈）。
    /// </summary>
    public interface IPawn : IPooled
    {
        /// <summary>本实体的出场代次与订阅登记。</summary>
        PawnLifetime Lifetime { get; }

        /// <summary>租出后调用（重置表现、登记订阅、开始计时）。</summary>
        void OnSpawn();

        /// <summary>归还前调用（停表、清订阅、复位状态）。</summary>
        void OnDespawn();
    }

    /// <summary>
    /// 对象池模块逻辑核（对标 KFramework 的 PawnModule）。
    /// 语义沿用 <see cref="TypedPoolHub{TBase}"/>：双键（类型, 名称）索引、下划线分组加权随机、
    /// 精确名不受分组影响；本类补的是「池边界上的生命周期」：
    /// Spawn = 租借 → <see cref="PawnLifetime.Begin"/> → <see cref="IPawn.OnSpawn"/>；
    /// Despawn = <see cref="IPawn.OnDespawn"/> → <see cref="PawnLifetime.End"/> → 归还。
    /// 引擎无关：Prefab 实例化/销毁由适配层注入工厂与销毁回调。
    /// </summary>
    public class PawnModuleCore
    {
        private readonly TypedPoolHub<IPawn> _hub;

        /// <param name="onDestroy">实例销毁回调（池满/无池可归时）；适配层用它释放 GameObject</param>
        /// <param name="random">随机源（可注入固定种子做确定性测试）</param>
        public PawnModuleCore(Action<IPawn>? onDestroy = null, Random? random = null)
        {
            _hub = new TypedPoolHub<IPawn>(onDestroy, random);
        }

        /// <summary>注册命名对象池（泛型形态）。</summary>
        /// <param name="name">注册名（含 <c>_</c> 自动归入前缀分组，如 Enemy_01 → 组 Enemy）</param>
        /// <param name="factory">实例工厂</param>
        /// <param name="preload">预加载数量</param>
        /// <param name="weight">分组随机权重（0 = 永不随机出现）</param>
        /// <param name="categoryType">分类类型键（与实际类型共享同一池）</param>
        public void Register<T>(string name, Func<T> factory, int preload = 0, int weight = 1,
            Type? categoryType = null) where T : class, IPawn
        {
            if (factory == null) throw new ArgumentNullException(nameof(factory));
            _hub.Register(typeof(T), name, () => factory(), preload, weight, categoryType);
        }

        /// <summary>注册命名对象池（Type 形态；按运行时类型注册，适配层扫描 Prefab 时用）。</summary>
        public void Register(Type type, string name, Func<IPawn> factory, int preload = 0, int weight = 1,
            Type? categoryType = null)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (factory == null) throw new ArgumentNullException(nameof(factory));
            _hub.Register(type, name, factory, preload, weight, categoryType);
        }

        /// <summary>租出实例：Lifetime 进入出场周期后触发 OnSpawn。</summary>
        public IPawn? Spawn<T>(string name = "") where T : class, IPawn => Spawn(typeof(T), name);

        /// <summary>租出的非泛型形态。</summary>
        public IPawn? Spawn(Type type, string name)
        {
            var pawn = _hub.Spawn(type, name);
            if (pawn == null) return null;

            try
            {
                pawn.Lifetime.Begin();
            }
            catch
            {
                // 重复租出等异常：实例已从池里取出，先还回去再抛，避免泄漏
                _hub.Despawn(pawn);
                throw;
            }

            pawn.OnSpawn();
            return pawn;
        }

        /// <summary>归还实例：OnDespawn → 代次失效并清订阅 → 回池。</summary>
        public void Despawn(IPawn? pawn)
        {
            if (pawn == null) return;
            pawn.OnDespawn();
            pawn.Lifetime.End();
            _hub.Despawn(pawn);
        }

        /// <summary>清空全部池（销毁缓存实例；已租出的不受影响）。</summary>
        public void Clear() => _hub.Clear();

        /// <summary>已注册池的描述（调试观测）。</summary>
        public IEnumerable<string> Describe() => _hub.Describe();
    }
}
