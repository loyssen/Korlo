using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>
    /// 玩法模块基类（纯 C# 宿主形态）——玩法系统宿主与模板/实例数据底座。
    /// 编排逻辑在 <see cref="GameplayModuleCore"/>（与引擎适配层的节点形态共用）；
    /// 本类为 ModuleBase 宿主：在 OnBeforeRegisterChildren（先于子级系统注册——Korlo 时序改良）
    /// 触发核的初始化（灌装 + 从实例分配），使子系统 OnInit 内 DataView 即可用。
    /// 详细语义（主/从视图、共享零拷贝、实例 O(1)、安全释放、DataFiller 反转依赖）见类注释
    /// <see cref="GameplayModuleCore"/> 与框架设计文档 §9.1。
    /// </summary>
    public abstract class GameplayModuleBase : ModuleBase
    {
        private readonly GameplayModuleCore _core = new();

        /// <summary>主数据（模块自建自持的唯一数据底座）。写入口一律经本模块 API。</summary>
        public GameplayData Data => _core.Data;

        /// <summary>
        /// 数据灌装委托（静态注册点）：游戏层在模块初始化前注册（如域子类 OnDataInit），
        /// 模块拉取执行一次即清空。转发逻辑核的静态口。
        /// </summary>
        public static Action<GameplayData>? DataFiller
        {
            get => GameplayModuleCore.DataFiller;
            set => GameplayModuleCore.DataFiller = value;
        }

        /// <summary>子系统数据就绪汇总（联调观测用）。</summary>
        public List<string> SystemDataReport => _core.SystemDataReport;

        protected override void OnBeforeRegisterChildren(IArchitecture architecture) =>
            _core.Initialize(ChildSystems);

        protected override void OnDeinit() => _core.Shutdown();

        // ══════════ 数据注册/注销/释放（外界唯一写入口，转发逻辑核）══════════

        /// <summary>注册/覆盖单个模板（从实例扁平字典同步推送）。</summary>
        public void RegisterTemplate(ActorData data) => _core.RegisterTemplate(data);

        /// <summary>注销单个模板（从实例同步移除）。</summary>
        public bool UnregisterTemplate(string id) => _core.UnregisterTemplate(id);

        /// <summary>注册/覆盖实例（物体生成时；id 必须等于 data.Id）。</summary>
        public void RegisterInstance(string id, ActorData data) => _core.RegisterInstance(id, data);

        /// <summary>注销实例（物体回收时，O(1)）。</summary>
        public bool UnregisterInstance(string id) => _core.UnregisterInstance(id);

        /// <summary>释放指定类型模板（活实例拒绝；从实例同步移除；释放后可重灌）。</summary>
        public bool TryRelease<TActor>() where TActor : ActorData => _core.TryRelease<TActor>();

        /// <summary>TryRelease 的非泛型形态。</summary>
        public bool TryRelease(Type actorType) => _core.TryRelease(actorType);

        /// <summary>玩法激活集变化后重跑收集分配（重建从实例）。</summary>
        public void Recollect() => _core.Recollect();
    }
}
