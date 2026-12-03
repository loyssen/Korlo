using System;
using System.Collections.Generic;
using System.Linq;
namespace Korlo.Core
{

    /// <summary>
    /// 池化对象自报回收键。TypedPoolHub 租借时写入，回收时据此定位所属池
    /// （分组随机命中变体时写入实际变体名，保证回收能找到正确的池）。
    /// </summary>
    public interface IPooled
    {
        /// <summary>注册类型键（注册时的类型，含分类键场景为分类类型）。</summary>
        Type? PoolType { get; set; }

        /// <summary>注册名键（分组随机命中时为实际变体名）。</summary>
        string PoolName { get; set; }
    }

    /// <summary>
    /// 按双键（类型, 名称）索引的类型化对象池枢纽——对象池化管理模块的核心逻辑
    /// （Unity 版 PawnModule 的通用化移植）。引擎无关：
    /// 工厂与销毁回调由适配层注入（如 Godot 的 PackedScene.Instantiate / QueueFree）。
    /// 语义：
    /// - 双键索引：每 (类型, 名称) 一个独立 <see cref="ObjectPool{T}"/>；
    /// - 分类键共享：Register 的 categoryType 与实际类型共享同一池
    ///   （如 Spawn&lt;Enemy&gt; 与 Spawn&lt;Boss&gt; 同名共享——适配层按继承链自动推分类）；
    /// - 分组随机：注册名含 <c>_</c> 自动归入前缀分组（如 Enemy_01/Enemy_02 → 组 Enemy），
    ///   Spawn(组名) 时按 weight 加权随机选变体（0=该变体永不随机出现；全 0 回退均匀）；
    /// - 精确 Spawn(变体名) 不受分组影响。
    /// </summary>
    public class TypedPoolHub<TBase> where TBase : class, IPooled
    {
        private readonly Dictionary<(Type, string), ObjectPool<TBase>> _pools = new();
        private readonly Dictionary<(Type, string), int> _weights = new();
        private readonly Dictionary<string, List<string>> _groups = new();
        // 分组随机的复用缓冲（生成热路径零分配；框架主线程单线程约定）
        private readonly List<string> _candidateBuffer = new();
        private readonly List<int> _weightBuffer = new();
        private readonly Action<TBase>? _onDestroy;
        private readonly Random _random;

        /// <param name="onDestroy">实例销毁回调（回收时池满 / 无池可归 / Clear——适配层做资源释放）</param>
        /// <param name="random">随机源（可注入固定种子做确定性测试）</param>
        public TypedPoolHub(Action<TBase>? onDestroy = null, Random? random = null)
        {
            _onDestroy = onDestroy;
            _random = random ?? new Random();
        }

        /// <summary>注册命名对象池（泛型形态）。</summary>
        /// <param name="name">注册名（含 `_` 自动归入前缀分组）</param>
        /// <param name="factory">实例工厂</param>
        /// <param name="preload">预加载数量</param>
        /// <param name="weight">分组随机权重（0=永不随机出现；默认 1）</param>
        /// <param name="categoryType">分类类型键（与实际类型共享同一池；null=不挂分类键）</param>
        public void Register<T>(string name, Func<T> factory, int preload = 0, int weight = 1,
            Type? categoryType = null) where T : TBase =>
            Register(typeof(T), name, () => factory(), preload, weight, categoryType);

        /// <summary>注册命名对象池（Type 形态）。重复注册覆盖并告警。</summary>
        public void Register(Type type, string name, Func<TBase> factory, int preload = 0, int weight = 1,
            Type? categoryType = null)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            name ??= string.Empty;

            var key = (type, name);
            if (_pools.ContainsKey(key))
                KorloLog.Warning($"[TypedPoolHub] {type.Name}「{name}」已注册，将被覆盖");

            var pool = new ObjectPool<TBase>(factory, preload, onDestroy: _onDestroy);
            _pools[key] = pool;
            _weights[key] = Math.Max(0, weight);

            // 分类键共享同一池（不覆盖已存在的分类键——首个实际类型赢）
            if (categoryType != null && categoryType != type)
            {
                var catKey = (categoryType, name);
                if (!_pools.ContainsKey(catKey))
                {
                    _pools[catKey] = pool;
                    _weights[catKey] = Math.Max(0, weight);
                }
            }

            // 下划线分组：Enemy_01 → 组 Enemy
            var idx = name.IndexOf('_');
            if (idx > 0)
            {
                var baseName = name[..idx];
                if (!_groups.TryGetValue(baseName, out var list))
                    _groups[baseName] = list = new List<string>();
                if (!list.Contains(name))
                    list.Add(name);
            }
        }

        /// <summary>从池中租借（精确名优先，miss 时同名分组加权随机）。</summary>
        public TBase? Spawn<T>(string name = "") where T : TBase => Spawn(typeof(T), name);

        /// <summary>Spawn 的非泛型形态。</summary>
        public TBase? Spawn(Type type, string name)
        {
            name ??= string.Empty;

            // 1. 精确匹配
            if (_pools.TryGetValue((type, name), out var pool))
                return DoSpawn(pool, type, name);

            // 2. 分组加权随机（如 Enemy → 从 Enemy_01/Enemy_02 中按权重选）
            if (name.Length > 0 && _groups.TryGetValue(name, out var group))
            {
                var candidates = _candidateBuffer;
                candidates.Clear();
                foreach (var variant in group)
                {
                    if (_pools.ContainsKey((type, variant)))
                        candidates.Add(variant);
                }

                if (candidates.Count > 0)
                {
                    var picked = PickWeightedVariant(type, candidates);
                    if (_pools.TryGetValue((type, picked), out var groupPool))
                        return DoSpawn(groupPool, type, picked); // 写实际变体名——回收能找到池
                }
            }

            KorloLog.Error($"[TypedPoolHub] {type.Name}「{name}」未注册，分组也无匹配");
            return null;
        }

        /// <summary>回收实例（按其自报键定位池；无池可归时销毁并告警）。</summary>
        public void Despawn(TBase? item)
        {
            if (item == null) return;

            if (item.PoolType != null && _pools.TryGetValue((item.PoolType, item.PoolName), out var pool))
            {
                pool.Return(item);
                return;
            }

            KorloLog.Warning($"[TypedPoolHub] {item.GetType().Name} 无可归属的池（键={item.PoolType?.Name}「{item.PoolName}」），直接销毁");
            _onDestroy?.Invoke(item);
        }

        /// <summary>清空全部池（销毁缓存实例；已租出的不受影响）。</summary>
        public void Clear()
        {
            foreach (var pool in _pools.Values.Distinct())
                pool.Clear();
            _pools.Clear();
            _weights.Clear();
            _groups.Clear();
        }

        /// <summary>已注册的池描述（调试观测）。</summary>
        public IEnumerable<string> Describe() =>
            _pools.Select(kv => $"{kv.Key.Item1.Name}「{kv.Key.Item2}」 缓存={kv.Value.CachedCount}");

        private TBase DoSpawn(ObjectPool<TBase> pool, Type type, string name)
        {
            var item = pool.Rent();
            item.PoolType = type;
            item.PoolName = name;
            return item;
        }

        /// <summary>
        /// 按 weight 加权随机选变体（0 权重排除；全 0 回退均匀随机）。
        /// </summary>
        private string PickWeightedVariant(Type type, List<string> candidates)
        {
            var total = 0;
            var weights = _weightBuffer;
            weights.Clear();
            weights.AddRange(new int[candidates.Count]);
            for (var i = 0; i < candidates.Count; i++)
            {
                weights[i] = _weights.TryGetValue((type, candidates[i]), out var w) ? Math.Max(0, w) : 1;
                total += weights[i];
            }

            if (total <= 0)
                return candidates[_random.Next(candidates.Count)];

            var roll = _random.Next(total);
            for (var i = 0; i < candidates.Count; i++)
            {
                roll -= weights[i];
                if (roll < 0)
                    return candidates[i];
            }

            return candidates[0];
        }
    }
}
