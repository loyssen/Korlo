namespace Korlo.Core;

/// <summary>
/// 玩法模块基类（GameplayModuleBase）——玩法系统宿主与模板/实例数据底座。
/// 模块自建并持有主 <see cref="Data"/>（纯框架实例：模板/实例双字典 + 类型索引）作为唯一数据底座；
/// 外界（数据灌装、物体实例生成/回收）一律经模块开放的数据注册/注销/释放 API 维护——
/// RegisterTemplate/UnregisterTemplate/RegisterInstance/UnregisterInstance/TryRelease
/// （转发主数据；模板面在注册/注销/释放时把扁平字典条目增/删同步推送所有已分配从实例，
/// 从实例类型索引 = 主数据内层容器同引用，自动一致）。
/// 每系统一个从实例：模块 OnBeforeRegisterChildren（先于子级系统注册——Korlo 时序改良）
/// 中按 UsedActorTypes 按需灌装（EnsureLoaded）再建从实例（索引引用分配 + 扁平字典按声明类型
/// （含子类）过滤初始化填入，值 = 同 ActorData 引用，保 GetTemplate(id) O(1) 且从实例即时可见）
/// → 注入系统 DataView → 随后子级系统注册（其 OnInit 中 DataView 已就绪）。
/// 数据灌装时序：游戏层在模块初始化前经静态 <see cref="DataFiller"/> 注册灌装委托（如域子类
/// OnDataInit——Data 注册先于本模块），模块拉取执行一次即清空，再执行收集分配。
/// 释放三路幂等（注销即释放，从实例丢弃即可，共享容器不动）：重收集换新从实例（Recollect）/
/// 模块 OnDeinit 清全部。
/// 实例注册/注销从实例零参与（物体生成/回收为高频路径）：实例索引内层为 Dictionary
/// （键=实例 Id，注销 O(1)）且主从共享同引用——RegisterInstance/UnregisterInstance
/// 只写主数据，不扇出推送从实例扁平字典；从实例实例扁平字典（DataDict）约定为空
/// （实例按 Id 查询仅主实例支持，经本模块 Data/API），从实例实例面 = 类型索引视图
/// （GetAll 走共享桶）；实例桶在分配时刻按「声明含子类」一次挂全（封闭集假设：实例具体类型
/// =编译期静态，运行期无动态类型生成，见 CollectAndAssign）。模板面（RegisterTemplate/
/// UnregisterTemplate/TryRelease）保持从实例扁平同步推送。
/// </summary>
public abstract class GameplayModuleBase : ModuleBase
{
    /// <summary>
    /// 声明类型 → 其全部具体（非抽象）派生类缓存（反射扫描结果；主线程访问，无需加锁）。
    /// 分配时刻按「声明含子类」预挂实例索引桶的依据。
    /// </summary>
    private static readonly Dictionary<Type, List<Type>> s_ConcreteSubclassCache = new();

    /// <summary>已分配从实例清单：系统 → 从实例（模块模板数据注册/注销/释放时的扁平字典同步推送目标）。</summary>
    private readonly Dictionary<GameplaySystem, GameplayData> _slaveViews = new();

    /// <summary>
    /// 主数据（模块自建自持的唯一数据底座：模板/实例双字典 + 类型索引）。
    /// 读查询面向所有非 GameplaySystem 消费方开放（约定级软隔离）；
    /// 主实例写入口（注册/注销/释放）一律经本模块 API 转发，禁直调——
    /// 直调无从实例扁平字典同步推送，必然主从分叉。
    /// </summary>
    public GameplayData Data { get; private set; } = null!;

    /// <summary>
    /// 数据灌装委托（静态注册点）：游戏层在模块初始化前注册（如域子类 OnDataInit——
    /// Data 注册先于 GameplayModuleBase，时序天然满足），模块拉取执行一次即清空。
    /// 框架层经此委托反转依赖，不引用游戏层数据源（如数据管线的表加载器）。
    /// </summary>
    public static Action<GameplayData>? DataFiller { get; set; }

    /// <summary>子系统数据就绪汇总（每次收集分配重建；每行 = 系统 → 就绪态/缺项）。联调观测用。</summary>
    public List<string> SystemDataReport { get; } = new();

    /// <summary>
    /// 子级系统注册前编排（Korlo 时序改良点）：自建主数据 → 拉取执行游戏层注册的数据灌装委托
    /// （一次即清）→ 收集分配（含系统从实例分配）。此后子级系统才注册进架构（其 OnInit 中
    /// DataView 已就绪——0.4.0「DataConfig 不得在 OnInit 消费」的陷阱就此消解）。
    /// 时序前提：Data 层先于本模块初始化（架构编排保证：Data → System → Module）。
    /// </summary>
    protected override void OnBeforeRegisterChildren(IArchitecture architecture)
    {
        Data = new GameplayData();

        if (DataFiller != null)
        {
            var fill = DataFiller;
            DataFiller = null;
            fill(Data);
        }
        else
        {
            KorloLog.Warning("[GameplayModuleBase] 数据灌装委托未注册（需在模块初始化前经游戏层 GameplayModuleBase.DataFiller 注册，主数据当前为空，校验将报缺数据）");
        }

        CollectAndAssign();
    }

    /// <summary>模块注销（架构 Deinit 链）：释放全部子系统从实例（注销即释放；共享容器不动）。</summary>
    protected override void OnDeinit()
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
    /// 从实例零参与——实例索引桶与主实例同 Dictionary 引用（分配时刻已按声明含子类挂全），
    /// 主侧增删自动可见；从实例 DataDict 约定为空，无扁平推送。
    /// id 必须等于 data.Id——外层字典与内层索引桶键一致性约定。
    /// </summary>
    public void RegisterInstance(string id, ActorData data)
    {
        if (data == null) return;
        if (id != data.Id)
        {
            KorloLog.Error($"[GameplayModuleBase] RegisterInstance 拒绝：id（{id}）必须等于 data.Id（{data.Id}）——外层字典与内层索引桶键一致性约定");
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
    /// 同步推送各从实例扁平字典移除（索引桶同引用，主侧清空自动可见）。
    /// 主数据侧释放禁直调 Data.TryRelease——漏从实例扁平同步（主从分叉）。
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
    /// 收集子系统并执行数据就绪校验 + 分配从实例：
    /// 声明类型按需灌装（主数据 EnsureLoaded，先于从实例构建——懒灌装 fill() 写主实例后，
    /// 从实例初始化同步才能吃到，避免「索引可见扁平不可见」休眠分叉）
    /// → 每系统新建从实例（模板索引按 UsedActorTypes 逐类型填入主数据内层列表同引用；
    /// 实例索引按「声明含子类」一次挂全主数据内层字典同引用；模板扁平字典按声明类型（含子类）
    /// 过滤初始化填入现存条目，值 = 同引用，可见数据的具体子类桶由 Sync 口补挂主实例同引用桶）
    /// → 注入系统 DataView → 就绪汇总。
    /// 玩法激活集变化（如小游戏上线/退场）后可再次调用（Recollect，重建从实例，旧实例整体丢弃）。
    /// </summary>
    public void CollectAndAssign()
    {
        SystemDataReport.Clear();
        _slaveViews.Clear();

        foreach (var sys in ChildSystems)
        {
            if (sys is not GameplaySystem gameplaySystem) continue;

            var usedTypes = gameplaySystem.UsedActorTypes ?? Type.EmptyTypes;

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
                //（GetOrAdd 预建主侧占位空桶再挂同引用）。运行期注册任何声明可见类型的实例时
                // 主侧复用预建桶，从实例同引用自动可见，无需运行期补挂
                //（封闭集假设：实例具体类型=编译期静态，运行期无动态类型生成；
                // 新类型=重编译=CollectAndAssign 重跑重新分配）
                slave.AssignInstanceTypeIndex(actorType, Data.GetOrAddInstanceIndex(actorType));
                var subclasses = GetConcreteSubclasses(actorType);
                for (var i = 0; i < subclasses.Count; i++)
                    slave.AssignInstanceTypeIndex(subclasses[i], Data.GetOrAddInstanceIndex(subclasses[i]));
            }

            // 模板扁平字典初始化同步：现存条目按声明类型（含子类）过滤填入（值 = 同 ActorData 引用）。
            // 实例面不做扁平初始化（从实例 DataDict 约定为空，实例可见性全部走共享索引桶）
            foreach (var data in Data.EnumerateTemplates()) slave.SyncTemplate(data.Id, data, Data);

            gameplaySystem.AssignDataView(slave);
            _slaveViews[gameplaySystem] = slave;

            gameplaySystem.DataReady = ready;
            SystemDataReport.Add(ready
                ? $"{gameplaySystem.GetType().Name} | 就绪（{usedTypes.Length} 类型）"
                : $"{gameplaySystem.GetType().Name} | 缺数据: {missing}");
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
    /// 分配时刻按「声明含子类」一次挂全实例索引桶的依据——封闭集假设：
    /// 实例具体类型集=编译期静态（ActorData 派生类均为静态代码/数据管线生成类型，运行期无
    /// 动态类型生成），故分配时刻挂全即完备；新增类型必然伴随重编译（重跑 CollectAndAssign 重新分配）。
    /// </summary>
    /// <returns>该类型的全部具体派生类（不含自身；静态缓存只读视图，勿修改）</returns>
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
