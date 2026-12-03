using System;
using System.Collections.Generic;
using System.Linq;
namespace Korlo.Core
{

    /// <summary>
    /// 玩法模块逻辑核——玩法系统宿主与模板/实例数据底座的全部编排逻辑，与宿主形态无关。
    /// 两种宿主共用：纯 C# 的 <see cref="GameplayModuleBase"/>（经 ModuleBase）与引擎适配层的
    /// 节点形态（如 Korlo.GodotGame 的 GameplayModuleNode）。宿主负责收集子系统并在"子级系统注册前"
    /// 的编排点调用 <see cref="Initialize"/>（时序语义见框架设计文档 §9.1 的陷阱消解）。
    /// 详细语义见 <see cref="GameplayModuleBase"/> 的类注释（逻辑在此核内实现）。
    /// </summary>
    public class GameplayModuleCore
    {
        /// <summary>
        /// 声明类型 → 其全部具体（非抽象）派生类缓存（反射扫描结果；主线程访问，无需加锁）。
        /// 分配时刻按「声明含子类」预挂实例索引桶的依据。
        /// </summary>
        private static readonly Dictionary<Type, List<Type>> s_ConcreteSubclassCache = new();

        /// <summary>已分配从实例清单：系统 → 从实例（模块模板数据注册/注销/释放时的扁平字典同步推送目标）。</summary>
        private readonly Dictionary<IGameplaySystem, GameplayData> _slaveViews = new();

        /// <summary>参与收集分配的子系统清单（Initialize 时快照；Recollect 复用）。</summary>
        private List<IGameplaySystem> _systems = new();

        /// <summary>
        /// 主数据（模块自建自持的唯一数据底座：模板/实例双字典 + 类型索引）。
        /// 读查询面向所有非 GameplaySystem 消费方开放（约定级软隔离）；
        /// 主实例写入口（注册/注销/释放）一律经本核 API 转发，禁直调——直调无从实例扁平字典同步推送。
        /// </summary>
        public GameplayData Data { get; private set; } = null!;

        /// <summary>
        /// 数据灌装委托（静态注册点）：游戏层在模块初始化前注册（如域子类 OnDataInit——
        /// Data 注册先于玩法模块，时序天然满足），模块拉取执行一次即清空。
        /// 框架层经此委托反转依赖，不引用游戏层数据源。
        /// </summary>
        public static Action<GameplayData>? DataFiller { get; set; }

        /// <summary>子系统数据就绪汇总（每次收集分配重建；每行 = 系统 → 就绪态/缺项）。联调观测用。</summary>
        public List<string> SystemDataReport { get; } = new();

        /// <summary>
        /// 初始化编排（宿主在"子级系统注册前"调用）：
        /// 自建主数据 → 拉取执行数据灌装委托（一次即清）→ 收集分配（含系统从实例分配）。
        /// 此后宿主注册子级系统，其 OnInit 中 DataView 已就绪。
        /// </summary>
        /// <param name="systems">宿主收集到的子系统（含非玩法系统，收集时过滤）</param>
        public void Initialize(IEnumerable<ISystem> systems)
        {
            Data = new GameplayData();
            _systems = systems.OfType<IGameplaySystem>().ToList();

            if (DataFiller != null)
            {
                var fill = DataFiller;
                DataFiller = null;
                fill(Data);
            }
            else
            {
                KorloLog.Warning("[GameplayModule] 数据灌装委托未注册（需在模块初始化前经游戏层 GameplayModuleBase.DataFiller 注册，主数据当前为空，校验将报缺数据）");
            }

            CollectAndAssign();
        }

        /// <summary>模块注销（架构 Deinit 链）：释放全部子系统从实例（注销即释放；共享容器不动）。</summary>
        public void Shutdown()
        {
            foreach (var kvp in _slaveViews)
                kvp.Key.ReleaseDataView();
            _slaveViews.Clear();
        }

        // ══════════ 数据注册/注销/释放（外界唯一写入口）══════════
        // 模板面：转发主数据 + 从实例扁平字典同步推送；实例面：只写主数据（从实例共享索引桶自动可见，从实例零参与）

        /// <summary>
        /// 注册/覆盖单个模板：主数据注册（含类型索引维护），随后把扁平字典条目同步推送所有已分配
        /// 从实例（条目 = 同 ActorData 引用，声明类型含子类过滤与具体子类桶补挂在从实例侧 Sync 口执行）；
        /// 从实例类型索引与主同 List 引用，新增即所见。先推 Remove 再推 Add：覆盖注册换类型时从实例不留旧条目。
        /// </summary>
        public void RegisterTemplate(ActorData data)
        {
            if (data == null) return;
            Data.RegisterTemplate(data);
            PushToSlaves(slave =>
            {
                slave.SyncTemplateRemove(data.Id);
                slave.SyncTemplate(data.Id, data, Data);
            });
        }

        /// <summary>注销单个模板：主数据移除（含类型索引维护），随后同步移除各从实例扁平字典条目。</summary>
        /// <returns>true = 注销成功；false = 键不存在</returns>
        public bool UnregisterTemplate(string id)
        {
            if (!Data.UnregisterTemplate(id)) return false;
            PushToSlaves(slave => slave.SyncTemplateRemove(id));
            return true;
        }

        /// <summary>
        /// 注册/覆盖实例（物体生成时调用）：主数据写入（实例字典 O(1) + 实例类型索引 O(1)），
        /// 从实例零参与——实例索引桶与主实例同 Dictionary 引用，主侧增删自动可见。
        /// id 必须等于 data.Id——外层字典与内层索引桶键一致性约定。
        /// </summary>
        public void RegisterInstance(string id, ActorData data)
        {
            if (data == null) return;
            if (id != data.Id)
            {
                KorloLog.Error($"[GameplayModule] RegisterInstance 拒绝：id（{id}）必须等于 data.Id（{data.Id}）——外层字典与内层索引桶键一致性约定");
                return;
            }

            Data[id] = data;
        }

        /// <summary>
        /// 注销实例（物体回收时调用）：主数据移除（实例字典 O(1) + 实例类型索引按 Id O(1) 移除），
        /// 从实例零参与——共享索引桶自动不可见，无扇出无推送。
        /// </summary>
        /// <returns>true = 注销成功；false = 键不存在</returns>
        public bool UnregisterInstance(string id) => Data.UnregisterInstance(id);

        /// <summary>
        /// 释放指定类型的模板数据（玩法退场/数据卸载的模块唯一入口）：转发主数据 TryRelease
        /// （活实例拒绝校验 + 模板移除 + 懒灌标记复位均在主侧执行），并把主侧实际移除的模板 Id 集
        /// 同步推送各从实例扁平字典移除。主数据侧释放禁直调 Data.TryRelease——漏从实例扁平同步。
        /// </summary>
        /// <returns>true = 已释放（或本就无该类型模板）；false = 拒绝（存在活实例）</returns>
        public bool TryRelease<TActor>() where TActor : ActorData => TryRelease(typeof(TActor));

        /// <summary>TryRelease 的非泛型形态。</summary>
        public bool TryRelease(Type actorType)
        {
            if (actorType == null) return false;
            var removedIds = new List<string>();
            if (!Data.TryRelease(actorType, removedIds)) return false;
            PushToSlaves(slave =>
            {
                for (var i = 0; i < removedIds.Count; i++) slave.SyncTemplateRemove(removedIds[i]);
            });
            return true;
        }

        // ══════════ 系统从实例分配与校验（注册即分配）══════════

        /// <summary>
        /// 收集子系统并执行数据就绪校验 + 分配从实例（语义详见 GameplayModuleBase 类注释）。
        /// 玩法激活集变化（如小游戏上线/退场）后可再次调用（Recollect，重建从实例，旧实例整体丢弃）。
        /// </summary>
        public void CollectAndAssign()
        {
            SystemDataReport.Clear();
            _slaveViews.Clear();

            foreach (var sys in _systems)
            {
                var usedTypes = sys.UsedActorTypes ?? Type.EmptyTypes;

                // 声明类型按需灌装（懒灌装器，主数据侧执行）先于从实例构建：
                // 懒灌装 fill() 写主实例后，下面的扁平字典初始化同步才能吃到灌装产物
                //（若后置：灌装经共享索引桶对已建从实例「索引可见」，而扁平字典已错过初始化填入
                //——两口径分叉且休眠到下一次注册才被推送补上）
                var ready = true;
                var missing = new System.Text.StringBuilder();
                foreach (var actorType in usedTypes)
                {
                    if (actorType == null) continue;
                    if (!Data.EnsureLoaded(actorType))
                    {
                        ready = false;
                        missing.Append(actorType.Name).Append(' ');
                    }
                }

                // 从实例构建：索引 = 主数据内层容器同引用（GetOrAdd 预建占位空容器，
                // 后续灌装/注册复用同一容器对象——同引用链全程成立，无同步开销）
                var slave = GameplayData.CreateSlave();
                foreach (var actorType in usedTypes)
                {
                    if (actorType == null) continue;

                    // 模板面：声明类型挂主数据同 List 引用桶（具体子类桶由 SyncTemplate 口补挂）
                    slave.AssignTemplateTypeIndex(actorType, Data.GetOrAddTemplateIndex(actorType));

                    // 实例面：按「声明含子类」一次挂全——声明类型 + 其全部具体子类桶
                    //（封闭集假设：实例具体类型=编译期静态，运行期无动态类型生成）
                    slave.AssignInstanceTypeIndex(actorType, Data.GetOrAddInstanceIndex(actorType));
                    var subclasses = GetConcreteSubclasses(actorType);
                    for (var i = 0; i < subclasses.Count; i++)
                        slave.AssignInstanceTypeIndex(subclasses[i], Data.GetOrAddInstanceIndex(subclasses[i]));
                }

                // 模板扁平字典初始化同步：现存条目按声明类型（含子类）过滤填入（值 = 同 ActorData 引用）。
                // 实例面不做扁平初始化（从实例 DataDict 约定为空，实例可见性全部走共享索引桶）
                foreach (var data in Data.EnumerateTemplates()) slave.SyncTemplate(data.Id, data, Data);

                sys.AssignDataView(slave);
                _slaveViews[sys] = slave;

                sys.DataReady = ready;
                SystemDataReport.Add(ready
                    ? $"{sys.GetType().Name} | 就绪（{usedTypes.Length} 类型）"
                    : $"{sys.GetType().Name} | 缺数据: {missing}");
            }
        }

        /// <summary>玩法激活集变化后重跑收集分配（重建从实例，旧实例整体丢弃）。</summary>
        public void Recollect() => CollectAndAssign();

        /// <summary>
        /// 向所有已分配从实例推送扁平字典同步（模块模板数据注册/注销/释放后的同步入口；
        /// 实例注册/注销不经此口——从实例实例面零参与高频路径）。
        /// </summary>
        private void PushToSlaves(Action<GameplayData> sync)
        {
            if (_slaveViews.Count == 0) return;
            foreach (var kvp in _slaveViews)
                sync(kvp.Value);
        }

        /// <summary>
        /// 枚举声明类型的全部具体（非抽象）派生类（含跨程序集，静态缓存）。
        /// 封闭集假设：实例具体类型集=编译期静态，分配时刻挂全即完备；
        /// 新增类型必然伴随重编译（重跑 CollectAndAssign 重新分配）。
        /// </summary>
        private static IReadOnlyList<Type> GetConcreteSubclasses(Type actorType)
        {
            if (s_ConcreteSubclassCache.TryGetValue(actorType, out var cached)) return cached;

            var result = new List<Type>();
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type?[] types;
                try { types = assembly.GetTypes(); }
                catch (System.Reflection.ReflectionTypeLoadException ex) { types = ex.Types; }
                foreach (var type in types)
                {
                    if (type == null || type.IsAbstract) continue;
                    if (actorType.IsAssignableFrom(type) && type != actorType) result.Add(type);
                }
            }

            s_ConcreteSubclassCache[actorType] = result;
            return result;
        }
    }
}
