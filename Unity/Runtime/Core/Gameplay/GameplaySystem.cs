using System;
namespace Korlo.Core
{

    /// <summary>
    /// 玩法系统非泛型基类——GameplayModuleBase 的枚举/校验/分发点：
    /// 壳经本类统一收集子系统的数据声明（UsedActorTypes），并在系统注册进模块时（分配时机早于
    /// 子系统 OnInit——Korlo 消解了 0.4.0 的时序陷阱）为其分配从实例
    /// <see cref="DataView"/>（注册即分配，注销即释放）：
    /// 从实例类型索引内层容器 = 主数据同引用（共享零拷贝），扁平字典由模块按声明类型
    /// （含子类）过滤同步推送——系统用标准 GameplayData API 直查自己的 DataView。
    /// 未分配（注册前/释放后）取数 → DataView 取用一次性告警 + null。
    /// 泛型域契约与自动绑定见 <see cref="GameplaySystem{T}"/>。
    /// </summary>
    public abstract class GameplaySystem : AbstractSystem, IGameplaySystem
    {
        /// <summary>
        /// 本系统所属数据域类型（多域路由键；泛型子类返回 typeof(T)，非泛型系统为 null）。
        /// </summary>
        public virtual Type? DomainType => null;

        /// <summary>
        /// 本系统消费的物体数据类型声明（数据依赖面）：
        /// GameplayModuleBase 壳据此执行按需灌装（EnsureLoaded）与启动期就绪校验，
        /// 并按声明为本系统分配从实例（索引与扁平字典均仅含声明类型及其子类，声明外类型对系统不可见）；
        /// 空数组 = 不依赖注册表（纯玩家数据玩法）。
        /// </summary>
        public virtual Type[] UsedActorTypes => Type.EmptyTypes;

        /// <summary>数据就绪校验结果（壳写入；false = 声明类型缺数据）。</summary>
        public bool DataReady { get; internal set; }

        private GameplayData? _dataView;
        private bool _warnedDataViewMissing;

        /// <summary>
        /// 本系统的从实例数据视图（模块按 UsedActorTypes 分配：类型索引 = 主数据同引用容器，
        /// 扁平字典 = 模块按声明类型（含子类）过滤同步推送的条目集）。
        /// 系统取数一律经标准 GameplayData API 直查本实例（GetTemplate(id) O(1)、GetTemplates/GetAll 走索引）；
        /// 仅含声明类型及其子类（声明外类型不可见）；从实例禁止直写（注册/注销经模块 API）。
        /// Korlo 分配时机早于系统 OnInit（模块 OnBeforeRegisterChildren 先于子级系统注册），
        /// OnInit/OnDomainBound 内即可安全取用——0.4.0 的「OnInit 不可用」陷阱已消解。
        /// 未分配（注册进模块前/释放后）取用 → 一次性告警 + null。
        /// </summary>
        protected GameplayData? DataView
        {
            get
            {
                if (_dataView == null && !_warnedDataViewMissing)
                {
                    _warnedDataViewMissing = true;
                    KorloLog.Warning($"[GameplaySystem] {GetType().Name} 的 DataView 未分配（注册进 GameplayModuleBase 后由壳按 UsedActorTypes 分配），取数被拒绝");
                }

                return _dataView;
            }
        }

        /// <summary>分配从实例（接口口：模块 CollectAndAssign 调用；告警标记复位）。</summary>
        void IGameplaySystem.AssignDataView(GameplayData view) => AssignDataView(view);

        /// <summary>
        /// 释放从实例（接口口：壳模块注销路径调用）。释放后可经重跑 Recollect 重新分配；
        /// 从实例整体丢弃即可，共享的类型索引内层容器不动。
        /// </summary>
        void IGameplaySystem.ReleaseDataView() => ReleaseDataView();

        bool IGameplaySystem.DataReady
        {
            get => DataReady;
            set => DataReady = value;
        }

        internal void AssignDataView(GameplayData view)
        {
            _dataView = view;
            _warnedDataViewMissing = false;
        }

        /// <summary>
        /// 释放从实例（internal：壳模块注销路径调用）。释放后可经重跑 Recollect 重新分配；
        /// 从实例整体丢弃即可，共享的类型索引内层容器不动。
        /// </summary>
        internal void ReleaseDataView()
        {
            _dataView = null;
            _warnedDataViewMissing = false;
            DataReady = false;
        }
    }

    /// <summary>
    /// 玩法系统泛型基类——T 为本系统所属玩家数据域（GameplayData 子类，注册为 IData）。
    /// OnInit 自动经架构解析并绑定本域（GetData&lt;T&gt;）；T 保留玩家槽位等游戏特有面
    /// （全系统共享同一批玩家数据）。物体数据（模板/实例）取数一律走基类 <see cref="GameplaySystem.DataView"/>
    /// （模块按 UsedActorTypes 分配的从实例，标准 GameplayData API 直查），不再经 T 承载模板/实例数据域。
    /// 子系统初始化入口为 <see cref="OnDomainBound"/>（OnInit 已密封，防覆盖丢绑定——
    /// 0.4.0 中子类覆盖 OnInit 忘记 base 调用会静默丢失域绑定）。
    /// </summary>
    public abstract class GameplaySystem<T> : GameplaySystem where T : GameplayData
    {
        /// <summary>本系统所属玩家数据域（强类型；OnInit 绑定，域未注册时为 null）。</summary>
        protected T? Domain;

        public override Type? DomainType => typeof(T);

        protected sealed override void OnInit()
        {
            Domain = this.GetData<T>();
            OnDomainBound();
        }

        /// <summary>域绑定完成后的子系统初始化入口（DataView 与 Domain 均已就绪）。</summary>
        protected virtual void OnDomainBound()
        {
        }
    }
}
