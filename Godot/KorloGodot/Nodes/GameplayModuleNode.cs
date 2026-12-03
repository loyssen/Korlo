using Godot;
using Korlo.Core;

namespace Korlo.GodotGame;

/// <summary>
/// 玩法模块节点形态（对应 Core 的 <see cref="GameplayModuleCore"/>）。
/// 编排逻辑共用 <see cref="GameplayModuleCore"/>：在"子级系统注册前"（ModuleNode 的
/// OnBeforeRegisterChildren 编排点）触发灌装与从实例分配。
/// 数据注册/注销/释放一律经本节点 API（主数据写入口唯一，从实例自动同步）。
/// </summary>
[GlobalClass]
public partial class GameplayModuleNode : ModuleNode
{
    private readonly GameplayModuleCore _core = new();

    /// <summary>主数据（模块自建自持的唯一数据底座）。写入口一律经本节点 API。</summary>
    public GameplayData Data => _core.Data;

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
