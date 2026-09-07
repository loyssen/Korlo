using Godot;
using Korlo.Core;

namespace Korlo.Adapter;

/// <summary>
/// 对象池模块节点（对应 Unity 版 PawnModule）。编排逻辑共用 Core 的
/// <see cref="TypedPoolHub{TBase}"/>（双键索引/分类键共享/分组加权随机/预热回收）。
/// 本模块负责 Godot 侧节点形态：实例挂本模块子树、租出恢复进程、归还停用、销毁 QueueFree。
/// 注册入口：RegisterScene（PackedScene 工厂）/ RegisterFactory（代码构造）。
/// </summary>
[GlobalClass]
public partial class PawnModuleNode : ModuleNode
{
    private TypedPoolHub<IPawnNode> _hub = null!;

    /// <summary>池枢纽（双键/分组/加权随机语义见 TypedPoolHub）。</summary>
    public TypedPoolHub<IPawnNode> Hub => _hub;

    protected override void OnBeforeRegisterChildren(IArchitecture architecture) =>
        _hub = new TypedPoolHub<IPawnNode>(onDestroy: node => ((Node)node).QueueFree());

    protected override void OnDeinit() => _hub.Clear();

    // ══════════ 注册 ══════════

    /// <summary>
    /// 注册场景变体到池。注册名含 `_` 自动归入前缀分组（Spawn(组名) 按权重随机选变体）；
    /// 分类键自动推导（继承链上直接派生 PawnNode 的类型——Spawn&lt;基类&gt; 与具体子类共享同池）。
    /// </summary>
    /// <param name="name">注册名（场景变体名）</param>
    /// <param name="scene">场景（根节点须为 T）</param>
    /// <param name="preload">预加载数量</param>
    /// <param name="weight">分组随机权重（0=永不随机出现）</param>
    public void RegisterScene<T>(string name, PackedScene scene, int preload = 0, int weight = 1)
        where T : Node, IPawnNode =>
        RegisterFactory(name, () => scene.Instantiate<T>(), preload, weight);

    /// <summary>注册代码构造的变体到池（无场景资产时使用；参数语义同 RegisterScene）。</summary>
    public void RegisterFactory<T>(string name, Func<T> factory, int preload = 0, int weight = 1)
        where T : Node, IPawnNode =>
        Hub.Register(typeof(T), name, () => WrapFactory(factory), preload, weight,
            GetCategoryType(typeof(T)));

    // ══════════ Spawn / Despawn ══════════

    /// <summary>从池租借（精确名优先，miss 时同名分组加权随机）；租出实例已挂树、恢复进程与可见性。</summary>
    public T? Spawn<T>(string name = "") where T : Node, IPawnNode
    {
        var pawn = (T?)Hub.Spawn<T>(name);
        if (pawn == null) return null;

        pawn.ProcessMode = ProcessModeEnum.Inherit;
        pawn.ApplyPoolActive(true);
        pawn.OnSpawn();
        return pawn;
    }

    /// <summary>归还池（OnDespawn → 停用进程与可见性 → 入缓存）。</summary>
    public void Despawn(IPawnNode pawn)
    {
        if (pawn is not Node node) return;

        pawn.OnDespawn();
        node.ProcessMode = ProcessModeEnum.Disabled;
        pawn.ApplyPoolActive(false);
        Hub.Despawn(pawn);
    }

    /// <summary>已注册池描述（调试观测）。</summary>
    public IEnumerable<string> Describe() => Hub.Describe();

    /// <summary>
    /// 工厂包装：实例化后挂本模块子树并置为池内休眠态（停用进程 + 不可见），
    /// 租出时经 Spawn 恢复。
    /// </summary>
    private T WrapFactory<T>(Func<T> factory) where T : Node, IPawnNode
    {
        var node = factory();
        AddChild(node);
        node.ProcessMode = ProcessModeEnum.Disabled;
        node.ApplyPoolActive(false);
        return node;
    }

    /// <summary>
    /// 分类类型推导（Unity 版 GetCategoryType 语义）：继承链上直接派生 PawnNode 的类型
    /// （Titan → Enemy；Enemy 自身即实际类型，不另挂分类键）。
    /// </summary>
    private static Type? GetCategoryType(Type type)
    {
        var t = type;
        while (t.BaseType != null)
        {
            if (t.BaseType == typeof(PawnNode))
                return t == type ? null : t;
            t = t.BaseType;
        }

        return null;
    }
}
