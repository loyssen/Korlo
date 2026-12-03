using Godot;
using Korlo.Core;

namespace Korlo.GodotGame;

/// <summary>
/// 视觉模块节点（对应 Unity 版 ViewModule）：
/// 1. 视图管理——扫描区域子节点（Global=playerId 0 / P1~PN=玩家 N）注册 ViewNode，
///    OpenView/CloseView/GetView/IsViewOpen（生命周期语义见 ViewModuleCore）；
/// 2. 特效管理——CreateEffect 经对象池租借；EnqueueEffect 排队按序播放（奖励演出不并发）。
/// 模块自身 _Process 驱动特效队列。
/// </summary>
[GlobalClass]
public partial class ViewModuleNode : ModuleNode
{
    private readonly ViewModuleCore _registry = new();
    private readonly EffectQueue _effectQueue = new();

    protected override void OnBeforeRegisterChildren(IArchitecture architecture) =>
        ScanViewZones();

    protected override void OnDeinit()
    {
        _effectQueue.Clear();
    }

    public override void _Process(double delta) => _effectQueue.Tick();

    // ══════════ 视图 API ══════════

    /// <summary>打开全局视图（playerId=0）。</summary>
    public T? OpenView<T>() where T : ViewNode => OpenView<T>(0);

    /// <summary>打开玩家区视图。</summary>
    public T? OpenView<T>(int playerId) where T : ViewNode =>
        _registry.Open(typeof(T), playerId) as T;

    /// <summary>关闭全局视图。</summary>
    public void CloseView<T>() where T : ViewNode => CloseView<T>(0);

    /// <summary>关闭玩家区视图。</summary>
    public void CloseView<T>(int playerId) where T : ViewNode =>
        _registry.Close(typeof(T), playerId);

    /// <summary>取视图（不改变开合状态）。</summary>
    public T? GetView<T>(int playerId = 0) where T : ViewNode =>
        _registry.Get(typeof(T), playerId) as T;

    /// <summary>视图是否打开。</summary>
    public bool IsViewOpen<T>(int playerId = 0) where T : ViewNode =>
        _registry.IsOpen(typeof(T), playerId);

    // ══════════ 特效 API ══════════

    /// <summary>从对象池租借特效（须先在 Pool 模块注册工厂）。</summary>
    public T? CreateEffect<T>(string effectName = "") where T : EffectNode =>
        this.GetModule<PawnModuleNode>().Spawn<T>(effectName);

    /// <summary>特效入队按序播放（立即隐藏，轮到才显示播放——前一结束出队下一个）。</summary>
    public void EnqueueEffect(EffectNode effect)
    {
        if (effect == null) return;
        _effectQueue.Enqueue(effect);
    }

    /// <summary>特效队列长度（观测）。</summary>
    public int QueuedEffectCount => _effectQueue.Count;

    /// <summary>扫描区域子节点：子节点名 Global→0，P1~PN→N；区域内全部 ViewNode 注册。</summary>
    private void ScanViewZones()
    {
        foreach (var child in GetChildren())
        {
            if (child is not Node zone) continue;

            var playerId = ParsePlayerId(zone.Name);
            foreach (var view in CollectViews(zone))
            {
                view.PlayerId = playerId;
                view.Visible = false; // 初始全隐藏（Unity 版 OnClose/Hide 对齐：Closed 起点）
                view.IsOpenState = false;
                _registry.Register(view);
            }
        }
    }

    private static IEnumerable<ViewNode> CollectViews(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is ViewNode view)
                yield return view;

            foreach (var nested in CollectViews(child))
                yield return nested;
        }
    }

    private static int ParsePlayerId(StringName zoneName)
    {
        var name = zoneName.ToString();
        if (string.IsNullOrEmpty(name) || name == "Global") return 0;
        if (name.Length > 1 && name[0] == 'P' && int.TryParse(name[1..], out var id)) return id;
        return 0;
    }
}
