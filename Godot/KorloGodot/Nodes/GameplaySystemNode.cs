using Godot;
using Korlo.Core;

namespace Korlo.GodotGame;

/// <summary>
/// 玩法系统节点形态（对应 Core 的 <see cref="GameplaySystem"/>）。
/// 挂在 GameplayModuleNode 子树下，由模块在"子级系统注册前"完成从实例分配——
/// OnInit/OnDomainBound 内 DataView 即可用（时序陷阱已消解，详见框架设计文档 §9.1）。
/// 语义与 Core 版一致：UsedActorTypes 声明数据依赖面，DataView 为声明过滤的系统级查询视图。
/// </summary>
[GlobalClass]
public partial class GameplaySystemNode : SystemNode, IGameplaySystem
{
    private GameplayData? _dataView;
    private bool _warnedDataViewMissing;

    /// <summary>本系统所属数据域类型（多域路由键；泛型形态返回 typeof(T)，非泛型为 null）。</summary>
    public virtual Type? DomainType => null;

    /// <summary>
    /// 消费的物体数据类型声明（数据依赖面）：模块据此按需灌装并分配从实例
    /// （仅声明类型及其子类可见）；空数组 = 纯玩家数据玩法。
    /// </summary>
    public virtual Type[] UsedActorTypes => Type.EmptyTypes;

    public bool DataReady { get; set; }

    /// <summary>
    /// 本系统的从实例数据视图（模块按 UsedActorTypes 分配）。取数经标准 GameplayData API 直查；
    /// 未分配时取用 → 一次性告警 + null。
    /// </summary>
    protected GameplayData? DataView
    {
        get
        {
            if (_dataView == null && !_warnedDataViewMissing)
            {
                _warnedDataViewMissing = true;
                Core.KorloLog.Warning($"[GameplaySystemNode] {GetType().Name} 的 DataView 未分配（注册进 GameplayModuleNode 后由壳按 UsedActorTypes 分配），取数被拒绝");
            }

            return _dataView;
        }
    }

    void IGameplaySystem.AssignDataView(GameplayData view)
    {
        _dataView = view;
        _warnedDataViewMissing = false;
    }

    void IGameplaySystem.ReleaseDataView()
    {
        _dataView = null;
        _warnedDataViewMissing = false;
        DataReady = false;
    }
}
