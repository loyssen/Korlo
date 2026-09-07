using Godot;
using Korlo.Core;

namespace Korlo.Adapter;

/// <summary>
/// 流程状态节点非泛型基类：承接 Inspector 可配置的转出转换（扁平平行数组——引擎原生类型，
/// 零 Resource 脚本依赖）。四个数组按下标对齐 = 第 i 个转换；<see cref="ConditionPropertyPaths"/>
/// 留空串表示该转换无条件（恒真自动转出）。多条件 AND 的复杂转换走代码 override（双轨约定）。
/// 约定：**子类代码 override Transitions 优先**；未 override 时本配置生效。
/// </summary>
public partial class FlowStateNodeBase : Node
{
    /// <summary>转换目标：状态枚举名数组（如 ["Playing"]；运行时解析，改名需同步场景）。</summary>
    [Export] public string[] TransitionToStates { get; set; } = Array.Empty<string>();

    /// <summary>数据条件路径数组（"类型名.成员名"；空串 = 无条件自动转出）。</summary>
    [Export] public string[] ConditionPropertyPaths { get; set; } = Array.Empty<string>();

    /// <summary>比较运算名数组（CompareOp 枚举名，如 ["GreaterEqual"]）。</summary>
    [Export] public string[] ConditionOps { get; set; } = Array.Empty<string>();

    /// <summary>常量比较值数组（UseReference 场景走代码声明）。</summary>
    [Export] public float[] ConditionValues { get; set; } = Array.Empty<float>();
}

/// <summary>
/// 流程状态节点（对应 Unity 版 Flow）：挂在流程线子树下，代表流程的一个阶段。
/// 状态值代码赋值（构造或场景外装配）；转换声明双轨：
/// 代码 override <see cref="Transitions"/>（优先）或 Inspector 配置
/// <see cref="FlowStateNodeBase.TransitionDefs"/>（约定：代码未 override 时生效）。
/// 状态语义由具体游戏决定（§8.3 方法论）。泛型类不可挂场景——游戏层用具体子类。
/// </summary>
public partial class FlowStateNode<TState> : FlowStateNodeBase, IFlowState<TState> where TState : struct, Enum
{
    public TState State { get; set; }

    /// <summary>所属流程线（构建时由流程线回填；<see cref="GetLine{TLine}"/> 取具体类型）。</summary>
    internal FlowLineNodeBase? LineBase { get; set; }

    /// <summary>
    /// 转出转换定义（数据条件组；null/空 = 不自动转出，须手动 ChangeFlow）。
    /// 默认从 Inspector 扁平配置（<see cref="FlowStateNodeBase.TransitionToStates"/> 四数组）构建；
    /// 子类代码 override 时完全接管（代码优先——多条件 AND 等复杂转换走这条轨）。
    /// </summary>
    public virtual FlowTransition<TState>[]? Transitions => BuildTransitionsFromInspector();

    private FlowTransition<TState>[]? BuildTransitionsFromInspector()
    {
        var targets = TransitionToStates;
        if (targets == null || targets.Length == 0) return null;

        var list = new List<FlowTransition<TState>>();
        for (var i = 0; i < targets.Length; i++)
        {
            var targetName = targets[i];
            if (string.IsNullOrEmpty(targetName)) continue;
            if (!Enum.TryParse(targetName, out TState toState))
            {
                KorloLog.Error($"[FlowStateNode] {GetType().Name} 的转换目标 '{targetName}' 不是 {typeof(TState).Name} 的枚举名（改名后需同步场景配置）");
                continue;
            }

            var path = i < ConditionPropertyPaths.Length ? ConditionPropertyPaths[i] : "";
            if (string.IsNullOrEmpty(path))
            {
                list.Add(new FlowTransition<TState>(toState)); // 无条件自动转出
                continue;
            }

            var opName = i < ConditionOps.Length ? ConditionOps[i] : "GreaterEqual";
            if (!Enum.TryParse<CompareOp>(opName, out var op))
            {
                KorloLog.Error($"[FlowStateNode] 比较运算名 '{opName}' 无效（须为 CompareOp 枚举名）");
                continue;
            }

            var value = i < ConditionValues.Length ? ConditionValues[i] : 0f;
            list.Add(new FlowTransition<TState>(toState, new Condition(path, op, value)));
        }

        return list.Count > 0 ? list.ToArray() : null;
    }

    /// <summary>代码条件（与 Transitions 同下标 AND 合并）。</summary>
    public virtual Func<TState, TState, bool>[]? TransitionConditions => null;

    /// <summary>取所属流程线的具体类型（状态内访问主体/架构入口）。</summary>
    protected TLine? GetLine<TLine>() where TLine : FlowLineNodeBase => LineBase as TLine;

    public virtual void OnEnter()
    {
    }

    public virtual void OnExit()
    {
    }

    public virtual void OnUpdate()
    {
    }

    public virtual void OnLateUpdate()
    {
    }

    public virtual void OnFixedUpdate()
    {
    }
}
