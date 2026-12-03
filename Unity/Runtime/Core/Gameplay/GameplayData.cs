using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>
    /// 玩法数据域聚合容器——模板/实例分离的扁平字典 + 类型索引 + 玩家槽位。
    /// 模板（静态出厂数据，InitData/懒灌装填充）与实例（运行时注册/注销）各自独立成字典；
    /// Id 前 4 位仅为数据格式约定，不参与键结构（无 Substring 分配、无双层哈希），按类型枚举走类型索引。
    /// 本容器实例分主从两种角色：
    /// 主实例 = GameplayModuleCore 自建并持有的数据底座（灌装/注册/注销唯一写入面，公共 API 全量可用）；
    /// 从实例 = 模块为每系统分配的查询视图（internal CreateSlave 工厂构建）——类型索引内层容器
    /// 与主实例同引用（共享零拷贝：模板桶=同 List、实例桶=同 Dictionary），模板扁平字典由模块按
    /// 系统声明类型（含子类）过滤同步推送（internal SyncTemplate 口，条目=同 ActorData 引用，
    /// GetTemplate(id) O(1)；过滤口径与主实例 HasAny/GetTemplates/GetAll 的 IsAssignableFrom
    /// 契约对齐——声明基类时其子类数据同样可见，且 Sync 口为数据具体子类补挂主实例同 List 引用桶，
    /// 从实例含子类查询语义一致）；从实例禁止直写（写入口拒绝并报错——直写会绕过主实例且污染共享索引）。
    /// 实例面从实例零参与注册/注销同步（高频路径：物体生成/回收）：实例索引内层为
    /// Dictionary（键=实例 Id，注销 O(1)）且与主实例同引用共享，从实例实例扁平字典（DataDict）约定保持空
    /// ——实例按 Id 查询仅主实例支持（经模块 Data/API），从实例实例面 = 类型索引视图
    /// （GetAll 走共享桶，主实例增删自动可见）；实例桶由分配时刻按「声明含子类」一次挂全
    /// （封闭集假设：实例具体类型=编译期静态，运行期无动态类型生成）。
    /// 玩家槽位仅注册为 IData 的域子类（T）实例有效（OnInit→OnDataInit→InitPlayer）；
    /// 模块主实例/从实例不创建槽位。
    /// </summary>
    public class GameplayData : AbstractData
    {
        /// <summary>模板字典：数据 Id → 模板（扁平结构，单字典单哈希）。</summary>
        protected readonly Dictionary<string, ActorData> TemplateDict = new();

        /// <summary>
        /// 实例字典：实例键（数据 Id，物体运行时注册/注销，如 Id+GUID）→ 实例。
        /// 仅主实例持有数据；从实例本字典约定保持空——实例按 Id 查询仅主实例支持（经模块 Data/API），
        /// 从实例实例面 = 类型索引视图（GetAll 走共享桶）。
        /// </summary>
        protected readonly Dictionary<string, ActorData> DataDict = new();

        /// <summary>模板类型索引：具体类型 → 该类型模板列表（GetTemplates/HasAny 的查询面）。</summary>
        private readonly Dictionary<Type, List<ActorData>> _templateTypeIndex = new();

        /// <summary>
        /// 实例类型索引：具体类型 → 该类型实例字典（实例 Id → 实例；GetAll 的查询面）。
        /// 内层以实例 Id 为键——注册/注销均 O(1)；从实例内层 = 主实例同 Dictionary 引用（共享桶增删自动可见）。
        /// </summary>
        private readonly Dictionary<Type, Dictionary<string, ActorData>> _instanceTypeIndex = new();

        /// <summary>从实例标记（internal CreateSlave 工厂置位）：从实例为模块同步的只读查询视图，写入口一律拒绝。</summary>
        private readonly bool _isSlave;

        /// <summary>玩家槽位：[0] = 全局数据，[1..PlayerCount] = 玩家（仅注册为 IData 的域子类实例创建）。</summary>
        protected readonly List<PlayerData> PlayerSlots = new();

        /// <summary>懒灌装器注册表（Type → 灌装委托）：声明消费的类型首次 EnsureLoaded 时执行一次，未声明的类型永不灌装。</summary>
        private readonly Dictionary<Type, Action> _lazyFillers = new();

        /// <summary>已执行过懒灌装的类型集合（防重复灌装；TryRelease 后移除以支持重灌）。</summary>
        private readonly HashSet<Type> _filledByLazy = new();

        /// <summary>公共构造（主实例/游戏层域子类用）。</summary>
        public GameplayData()
        {
        }

        /// <summary>从实例构造（internal：仅 CreateSlave 工厂调用，置从实例标记）。</summary>
        internal GameplayData(bool isSlave)
        {
            _isSlave = isSlave;
        }

        /// <summary>玩家数量（玩家槽位 [1..PlayerCount]，[0] 为全局；游戏层在注册前设置）。</summary>
        public ConstraintsProperty<int> PlayerCount { get; } = new(1);

        /// <summary>玩家槽位访问：[0] = 全局数据，[1..PlayerCount] = 玩家（仅域子类实例有效）。</summary>
        public PlayerData this[int index]
        {
            get
            {
                if (index < 0 || index > PlayerCount.Value)
                    throw new IndexOutOfRangeException("玩家索引越界");

                return PlayerSlots[index];
            }
        }

        /// <summary>数据域初始化入口（IData 链触发：注册进架构时 OnInit → 本方法）。</summary>
        public virtual void OnDataInit()
        {
            InitPlayer();
        }

        /// <summary>架构注册（RegisterData→Init）时执行 OnDataInit——玩家槽位创建的唯一触发点。</summary>
        protected override void OnInit() => OnDataInit();

        /// <summary>玩家槽位创建（单点：远期多域共享玩家上下文时仅需改此处的注入方式）。</summary>
        protected virtual void InitPlayer()
        {
            PlayerSlots.Add(new PlayerData());
            for (var i = 0; i < PlayerCount.Value; i++)
                PlayerSlots.Add(new PlayerData());
        }

        // ══════════ 实例读写（运行时注册/注销）══════════

        /// <summary>
        /// 实例读写（运行时注册/注销）：键 = 实例键（数据 Id）。
        /// 物体生成时注册，回收时经 <see cref="UnregisterInstance"/> 注销（从实例拒绝写入）。
        /// 读为主实例语义——从实例 DataDict 约定为空（实例按 Id 查询仅主实例支持，经模块 Data/API）。
        /// </summary>
        public ActorData? this[string id]
        {
            get
            {
                if (_isSlave)
                {
                    KorloLog.Error("[GameplayData] 从实例不支持实例按 Id 查询（DataDict 约定为空；实例按 Id 查询仅主实例支持，经 GameplayModuleCore Data/API）");
                    return null;
                }

                return DataDict[id];
            }
            set
            {
                if (RejectSlaveWrite("实例索引器 this[string].set")) return;
                if (DataDict.TryGetValue(id, out var old)) RemoveFromInstanceIndex(_instanceTypeIndex, old);
                DataDict[id] = value!;
                AddToInstanceIndex(_instanceTypeIndex, value!);
            }
        }

        /// <summary>
        /// 注销实例（物体回收时调用），同步移出实例类型索引（从实例拒绝写入）。
        /// 实例字典 + 索引内层 Dictionary 按 Id 移除，全程 O(1)。
        /// </summary>
        /// <returns>true = 注销成功；false = 键不存在</returns>
        public bool UnregisterInstance(string id)
        {
            if (RejectSlaveWrite(nameof(UnregisterInstance))) return false;
            if (!DataDict.TryGetValue(id, out var data)) return false;
            DataDict.Remove(id);
            RemoveFromInstanceIndex(_instanceTypeIndex, data);
            return true;
        }

        // ══════════ 模板写入面 ══════════

        /// <summary>
        /// 批量注册模板数据。从实例在批量口整体拒绝（先拦可一次报清并免无效遍历）。
        /// </summary>
        public virtual void InitData<TActor>(TActor[] templates) where TActor : ActorData
        {
            if (RejectSlaveWrite(nameof(InitData))) return;
            foreach (var data in templates)
                RegisterTemplate(data);
        }

        /// <summary>注册/覆盖单个模板（同步维护模板类型索引；覆盖时旧模板移出索引；从实例拒绝写入）。</summary>
        public void RegisterTemplate(ActorData data)
        {
            if (RejectSlaveWrite(nameof(RegisterTemplate))) return;
            if (TemplateDict.TryGetValue(data.Id, out var old)) RemoveFromTemplateIndex(_templateTypeIndex, old);
            TemplateDict[data.Id] = data;
            AddToTemplateIndex(_templateTypeIndex, data);
        }

        /// <summary>
        /// 注销单个模板（同步移出模板类型索引；从实例拒绝写入）。
        /// 供 GameplayModuleCore 的 UnregisterTemplate 转发（与 UnregisterInstance 语义对齐）。
        /// </summary>
        /// <returns>true = 注销成功；false = 键不存在</returns>
        public bool UnregisterTemplate(string id)
        {
            if (RejectSlaveWrite(nameof(UnregisterTemplate))) return false;
            if (!TemplateDict.TryGetValue(id, out var data)) return false;
            TemplateDict.Remove(id);
            RemoveFromTemplateIndex(_templateTypeIndex, data);
            return true;
        }

        // ══════════ 模板访问面（静态出厂数据，系统消费）══════════

        /// <summary>按数据 Id 取模板；不存在抛 KeyNotFoundException（判存在用 HasTemplate/TryGetTemplate）。</summary>
        public ActorData GetTemplate(string id) => TemplateDict[id];

        /// <summary>按数据 Id 取模板（null 安全）。</summary>
        public bool TryGetTemplate(string id, out ActorData? template) =>
            TemplateDict.TryGetValue(id, out template);

        /// <summary>按数据 Id 取指定类型模板（null 安全；类型不符返回 null）。</summary>
        public T? GetTemplate<T>(string id) where T : ActorData =>
            TryGetTemplate(id, out var data) ? data as T : null;

        /// <summary>是否存在指定数据 Id 的模板。</summary>
        public bool HasTemplate(string id) => TemplateDict.ContainsKey(id);

        // ══════════ 类型化查询面（系统数据声明的消费侧，走类型索引）══════════

        /// <summary>模板中是否存在指定类型（含子类）的物体数据——数据就绪判据。</summary>
        public bool HasAny<TActor>() where TActor : ActorData => HasAny(typeof(TActor));

        /// <summary>HasAny 的非泛型形态（壳按 Type 声明循环调用）。</summary>
        public bool HasAny(Type actorType)
        {
            foreach (var kvp in _templateTypeIndex)
            {
                if (actorType.IsAssignableFrom(kvp.Key) && kvp.Value.Count > 0) return true;
            }

            return false;
        }

        /// <summary>取指定类型（含子类）的全部模板——生成类系统的出厂数据面。</summary>
        public List<TActor> GetTemplates<TActor>() where TActor : ActorData
        {
            var result = new List<TActor>();
            foreach (var kvp in _templateTypeIndex)
            {
                if (!typeof(TActor).IsAssignableFrom(kvp.Key)) continue;
                for (var i = 0; i < kvp.Value.Count; i++) result.Add((TActor)kvp.Value[i]);
            }

            return result;
        }

        /// <summary>
        /// 取实例中指定类型（含子类）的全部运行时实例——场上活物体。
        /// 实例索引内层为 Dictionary（实例 Id → 实例），主从实例共享同引用桶——
        /// 从实例查询与主实例同口径自动一致（从实例实例面 = 类型索引视图）。
        /// </summary>
        public List<TActor> GetAll<TActor>() where TActor : ActorData
        {
            var result = new List<TActor>();
            foreach (var kvp in _instanceTypeIndex)
            {
                if (!typeof(TActor).IsAssignableFrom(kvp.Key)) continue;
                foreach (var data in kvp.Value.Values) result.Add((TActor)data);
            }

            return result;
        }

        // ══════════ 按需灌装与安全释放 ══════════

        /// <summary>
        /// 注册某物体数据类型的懒灌装器（注册不触发执行；首次 EnsureLoaded 时执行一次）。
        /// 灌装器内部应走 InitData/RegisterTemplate 或等价填充。
        /// </summary>
        /// <param name="fill">灌装委托（如：从数据管线导出的 json 表填充该类型全部模板）</param>
        public void RegisterLazyFill<TActor>(Action fill) where TActor : ActorData =>
            _lazyFillers[typeof(TActor)] = fill;

        /// <summary>确保指定类型模板已灌装：已有数据直接通过；无数据但有懒灌装器则执行灌装。</summary>
        /// <returns>true = 数据就绪；false = 无数据且无灌装器（声明缺数据，调用方校验告警）</returns>
        public bool EnsureLoaded<TActor>() where TActor : ActorData => EnsureLoaded(typeof(TActor));

        /// <summary>EnsureLoaded 的非泛型形态（壳按 Type 声明循环调用）。</summary>
        public bool EnsureLoaded(Type actorType)
        {
            if (HasAny(actorType)) return true;
            if (_lazyFillers.TryGetValue(actorType, out var fill) && _filledByLazy.Add(actorType))
                fill();

            return HasAny(actorType);
        }

        /// <summary>
        /// 释放指定类型的模板数据（玩法退场/数据卸载；从实例拒绝调用——会清空共享索引列表）。
        /// 安全约束：实例中仍存在该类型（含子类）的运行时实例（场上活物体）时拒绝释放并告警——
        /// 先回收物体（实例注销）再释放；释放后懒灌装标记复位，可 EnsureLoaded 重灌。
        /// 主实例侧释放一律建议经 GameplayModuleCore 的 TryRelease 包装（转发本口并
        /// 同步推送各从实例扁平字典移除）；直调本口无从实例同步，仅限确认无从实例时使用。
        /// </summary>
        /// <returns>true = 已释放（或本就无该类型模板）；false = 拒绝（存在活实例）</returns>
        public bool TryRelease<TActor>() where TActor : ActorData => TryRelease(typeof(TActor));

        /// <summary>TryRelease 的非泛型形态。</summary>
        public bool TryRelease(Type actorType) => TryRelease(actorType, null);

        /// <summary>
        /// TryRelease 的内部形态（模块包装用）：额外输出主侧实际移除的模板 Id 集，
        /// 供模块向各从实例推送扁平字典移除（索引桶同引用自动清空，无需逐桶同步）。
        /// </summary>
        internal bool TryRelease(Type actorType, List<string>? removedTemplateIds)
        {
            if (RejectSlaveWrite(nameof(TryRelease))) return false;

            // 实例索引内层 Dictionary 的 Count 即该类型场上活物体数（>0 = 有活物体，拒绝释放）
            foreach (var kvp in _instanceTypeIndex)
            {
                if (actorType.IsAssignableFrom(kvp.Key) && kvp.Value.Count > 0)
                {
                    KorloLog.Warning($"[GameplayData] TryRelease({actorType.Name}) 拒绝：实例中仍存在该类型运行时实例（场上活物体，先回收再释放）");
                    return false;
                }
            }

            foreach (var kvp in _templateTypeIndex)
            {
                if (!actorType.IsAssignableFrom(kvp.Key)) continue;
                for (var i = 0; i < kvp.Value.Count; i++)
                {
                    TemplateDict.Remove(kvp.Value[i].Id);
                    removedTemplateIds?.Add(kvp.Value[i].Id);
                }

                kvp.Value.Clear();
            }

            _filledByLazy.Remove(actorType);
            return true;
        }

        // ══════════ 类型索引分配访问（internal，索引引用分配用）══════════

        /// <summary>
        /// 取或建指定类型的模板索引列表（internal：GameplayModuleCore 在主实例上分配从实例索引引用用）。
        /// 返回主索引中该类型内层列表的引用——类型尚无数据时预建占位空列表，后续灌装/注册
        /// （AddToTemplateIndex）复用同一列表对象，共享该引用的从实例即时可见新增数据（同引用无同步）。
        /// </summary>
        internal List<ActorData> GetOrAddTemplateIndex(Type actorType)
        {
            if (!_templateTypeIndex.TryGetValue(actorType, out var list))
            {
                list = new List<ActorData>();
                _templateTypeIndex[actorType] = list;
            }

            return list;
        }

        /// <summary>
        /// 取或建指定类型的实例索引字典（internal：语义同模板版——运行时实例注册/注销经
        /// AddToInstanceIndex/RemoveFromInstanceIndex 复用同一字典，共享引用不断链）。内层以实例 Id 为键：注册/注销均 O(1)。
        /// </summary>
        internal Dictionary<string, ActorData> GetOrAddInstanceIndex(Type actorType)
        {
            if (!_instanceTypeIndex.TryGetValue(actorType, out var dict))
            {
                dict = new Dictionary<string, ActorData>();
                _instanceTypeIndex[actorType] = dict;
            }

            return dict;
        }

        // ══════════ 从实例构建与同步（internal，GameplayModuleCore 专用）══════════

        /// <summary>
        /// 从实例工厂（internal：GameplayModuleCore 为每系统分配从实例用）。
        /// 从实例 = 系统级查询视图：模板索引经 AssignTemplateTypeIndex 填入主实例内层列表引用
        /// （声明类型 + SyncTemplate 口按可见数据补挂的具体子类类型），模板扁平字典经 SyncTemplate
        /// 按声明类型（含子类）过滤同步；实例索引经 AssignInstanceTypeIndex 填入主实例内层字典
        /// 同引用（分配时刻按「声明含子类」一次挂全），实例扁平字典（DataDict）约定保持空；
        /// 写入口一律拒绝。
        /// </summary>
        /// <returns>新的从实例（未分配索引前查询为空）</returns>
        internal static GameplayData CreateSlave() => new(isSlave: true);

        /// <summary>
        /// 分配模板类型索引引用（internal：模块按系统声明的 UsedActorTypes 逐类型调用，Sync 口补挂具体子类同此口）。
        /// 值 = 主实例模板索引内层列表的直接引用（同对象共享，非拷贝）。
        /// </summary>
        internal void AssignTemplateTypeIndex(Type actorType, List<ActorData> list) =>
            _templateTypeIndex[actorType] = list;

        /// <summary>
        /// 分配实例类型索引引用（internal：模块分配从实例时逐类型调用——声明类型及其全部具体子类一次挂全）。
        /// 值 = 主实例实例索引内层字典的直接引用（同对象共享，非拷贝）。
        /// 从实例实例桶只在分配时刻展开（封闭集假设：实例具体类型=编译期静态，运行期无动态类型生成），
        /// 运行期注册/注销不补挂——实例高频路径从实例零参与。
        /// </summary>
        internal void AssignInstanceTypeIndex(Type actorType, Dictionary<string, ActorData> dict) =>
            _instanceTypeIndex[actorType] = dict;

        /// <summary>
        /// 模板扁平字典同步推送（internal：模块 RegisterTemplate 后与分配时初始化同步调用）。
        /// 声明过滤为含子类口径：索引键集中存在声明类型 t 使 t.IsAssignableFrom(数据具体类型) 才写入
        /// （与主实例 HasAny/GetTemplates 契约对齐——声明基类时子类数据同样可见）；
        /// 通过且数据具体类型桶未挂时，先从主实例补挂该具体类型的同 List 引用桶
        /// ——保证从实例 GetTemplates&lt;子类&gt;/GetAll&lt;子类&gt; 与主实例语义一致，索引与扁平两口径始终同含同删。
        /// 条目 = 同 ActorData 引用。
        /// </summary>
        internal void SyncTemplate(string id, ActorData data, GameplayData master)
        {
            if (data == null) return;
            var concreteType = data.GetType();
            if (!IndexKeyVisible(_templateTypeIndex, concreteType)) return;
            if (!_templateTypeIndex.ContainsKey(concreteType))
                AssignTemplateTypeIndex(concreteType, master.GetOrAddTemplateIndex(concreteType));
            TemplateDict[id] = data;
        }

        /// <summary>模板扁平字典同步移除（internal：模块 UnregisterTemplate/TryRelease 后调用）。</summary>
        internal void SyncTemplateRemove(string id) => TemplateDict.Remove(id);

        /// <summary>
        /// 枚举主实例全部模板（internal：模块分配从实例时做模板扁平字典初始化同步用）。
        /// 实例面不做扁平初始化同步（从实例 DataDict 约定为空，实例可见性全部走共享索引桶）。
        /// </summary>
        internal IEnumerable<ActorData> EnumerateTemplates() => TemplateDict.Values;

        // ══════════ 索引维护 ══════════

        /// <summary>
        /// 从实例写拒绝检查：从实例是模块同步的只读查询视图——直写会绕过主实例（主从分叉），
        /// 且会污染共享的类型索引内层列表（主实例与其他从实例随之串档）。
        /// 数据注册/注销一律经 GameplayModuleCore API，由模块转发主实例并同步推送各从实例。
        /// </summary>
        /// <param name="api">被拒绝的写入口名（日志定位用）</param>
        /// <returns>true = 本实例为从实例且写已被拒绝；false = 主实例，允许写</returns>
        private bool RejectSlaveWrite(string api)
        {
            if (!_isSlave) return false;
            KorloLog.Error($"[GameplayData] 从实例不允许直接调用 {api}（数据注册/注销一律经 GameplayModuleCore API，由模块同步主从）");
            return true;
        }

        /// <summary>
        /// 从实例索引键集的含子类可见性判定：存在键 t（声明类型或已补挂的具体类型）使
        /// t.IsAssignableFrom(数据具体类型)。与主实例 HasAny/GetTemplates/GetAll 的 IsAssignableFrom
        /// 口径对齐；补挂键必为某声明类型的子类，可见性判定与仅按声明集判定等价（无口径漂移）。
        /// </summary>
        private static bool IndexKeyVisible(Dictionary<Type, List<ActorData>> index, Type concreteType)
        {
            foreach (var key in index.Keys)
            {
                if (key.IsAssignableFrom(concreteType)) return true;
            }

            return false;
        }

        /// <summary>将数据加入模板类型索引（按具体类型归档；已含同引用则跳过）。</summary>
        private static void AddToTemplateIndex(Dictionary<Type, List<ActorData>> index, ActorData data)
        {
            var type = data.GetType();
            if (!index.TryGetValue(type, out var list)) index[type] = list = new List<ActorData>();
            if (!list.Contains(data)) list.Add(data);
        }

        /// <summary>
        /// 将数据移出模板类型索引（按引用移除）。
        /// 清空后保留键（空列表）：系统持有的内层列表引用与主索引共享同一对象——若移除键，
        /// 该类型下次注册时 AddToTemplateIndex 会新建列表，系统侧旧引用失联断链
        /// （运行时实例注册/注销循环下 GetAll 永远为空）；保留空条目后所有消费方均按 Count 判定，公共行为不变。
        /// </summary>
        private static void RemoveFromTemplateIndex(Dictionary<Type, List<ActorData>> index, ActorData data)
        {
            if (index.TryGetValue(data.GetType(), out var list))
                list.Remove(data);
        }

        /// <summary>
        /// 将数据加入实例类型索引（按具体类型归档，内层键=实例 Id）。O(1) 直写；
        /// 同 Id 覆盖注册时与实例字典同键覆盖，口径一致。
        /// </summary>
        private static void AddToInstanceIndex(Dictionary<Type, Dictionary<string, ActorData>> index, ActorData data)
        {
            if (string.IsNullOrEmpty(data.Id))
            {
                KorloLog.Error("[GameplayData] AddToInstanceIndex 拒绝：data.Id 为空（内层键=实例 Id，空键会污染索引桶）");
                return;
            }

            var type = data.GetType();
            if (!index.TryGetValue(type, out var dict)) index[type] = dict = new Dictionary<string, ActorData>();
            dict[data.Id] = data;
        }

        /// <summary>
        /// 将数据移出实例类型索引（按实例 Id 移除，O(1)）。
        /// 清空后保留键（空字典）：与模板版同理——共享引用断链防护。
        /// </summary>
        private static void RemoveFromInstanceIndex(Dictionary<Type, Dictionary<string, ActorData>> index, ActorData data)
        {
            if (index.TryGetValue(data.GetType(), out var dict))
                dict.Remove(data.Id);
        }
    }
}
