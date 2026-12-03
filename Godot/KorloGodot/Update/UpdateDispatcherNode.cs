using Godot;
using Korlo.Core;

namespace Korlo.GodotGame;

/// <summary>
/// 更新分发节点（MainUpdateDispatcher 的 Godot 形态）：
/// 把引擎帧驱动汇聚给注册的 <see cref="ITick"/> 实现（合并委托调用，无逐帧遍历开销）。
/// OnUpdate 经 _Process；OnLateUpdate 经内部高 process_priority 子节点（同帧末尾执行，
/// 对应 Unity LateUpdate）。场景中放一个即可（挂在 ArchitectureViewNode 子树下）。
/// </summary>
[GlobalClass]
public partial class UpdateDispatcherNode : Node
{
    /// <summary>场景级单例引用（_Ready 置位、_ExitTree 清除；扩展方法经此访问）。</summary>
    public static UpdateDispatcherNode? Instance { get; private set; }

    private readonly FastList<IUpdate> _updates = new();
    private readonly FastList<ILateUpdate> _lateUpdates = new();
    private Action<double>? _mergedUpdate;
    private Action<double>? _mergedLateUpdate;
    private LateTickNode? _lateTickNode;

    public override void _Ready()
    {
        Instance = this;

        // 后期驱动：高优先级子节点（数值越大越晚执行），同帧末尾回调 OnLateUpdate
        _lateTickNode = new LateTickNode { Name = "LateTick", ProcessPriority = int.MaxValue };
        _lateTickNode.DriveLate += delta => _mergedLateUpdate?.Invoke(delta);
        AddChild(_lateTickNode);
    }

    /// <summary>注册逐帧驱动（IUpdate/ILateUpdate 按实现接口分别挂载，重复注册忽略）。</summary>
    public void Register(ITick tickObj)
    {
        if (tickObj == null) return;

        if (tickObj is IUpdate update && !_updates.Contains(update))
        {
            _updates.Add(update);
            _mergedUpdate += update.OnUpdate;
        }

        if (tickObj is ILateUpdate lateUpdate && !_lateUpdates.Contains(lateUpdate))
        {
            _lateUpdates.Add(lateUpdate);
            _mergedLateUpdate += lateUpdate.OnLateUpdate;
        }
    }

    /// <summary>注销逐帧驱动。</summary>
    public void Unregister(ITick tickObj)
    {
        if (tickObj == null) return;

        if (tickObj is IUpdate update && _updates.Remove(update))
            _mergedUpdate -= update.OnUpdate;

        if (tickObj is ILateUpdate lateUpdate && _lateUpdates.Remove(lateUpdate))
            _mergedLateUpdate -= lateUpdate.OnLateUpdate;
    }

    public override void _Process(double delta) => _mergedUpdate?.Invoke(delta);

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
        _updates.Clear();
        _lateUpdates.Clear();
        _mergedUpdate = null;
        _mergedLateUpdate = null;
        _lateTickNode?.QueueFree();
        _lateTickNode = null;
    }

    /// <summary>后期驱动内部子节点：仅负责把自身 _Process 转发为 DriveLate 事件。</summary>
    private sealed partial class LateTickNode : Node
    {
        public event Action<double>? DriveLate;

        public override void _Process(double delta) => DriveLate?.Invoke(delta);
    }
}

public static class UpdateDispatcherExtensions
{
    /// <summary>注册到场景更新分发节点（场景无 UpdateDispatcherNode 时静默忽略）。</summary>
    public static void RegisterTick(this ITick tickObj) =>
        UpdateDispatcherNode.Instance?.Register(tickObj);

    /// <summary>从场景更新分发节点注销。</summary>
    public static void UnregisterTick(this ITick tickObj) =>
        UpdateDispatcherNode.Instance?.Unregister(tickObj);
}
