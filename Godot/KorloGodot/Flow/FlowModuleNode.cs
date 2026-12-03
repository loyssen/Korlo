using Godot;
using Korlo.Core;

namespace Korlo.GodotGame;

/// <summary>
/// 流程模块节点（对应 Unity 版 FlowModule）：收集子级流程线并初始化，
/// 按具体类型聚合（<see cref="GetFlowlines{T}"/>——同类型多条并存，如每玩家一条；
/// 注册在模块自有类型表而非架构容器——容器为每类型单实例，流程线天然多条）。
/// 流程线不注册进架构，经本模块获取（GetFlowline&lt;T&gt;/GetFlowlines&lt;T&gt;）。
/// </summary>
[GlobalClass]
public partial class FlowModuleNode : ModuleNode
{
    private readonly Dictionary<Type, List<FlowLineNodeBase>> _lines = new();

    /// <summary>取指定类型的全部流程线（无则空表；多玩家场景）。</summary>
    public IReadOnlyList<FlowLineNodeBase> GetFlowlines<T>() where T : FlowLineNodeBase
    {
        return _lines.TryGetValue(typeof(T), out var list) ? list : Array.Empty<FlowLineNodeBase>();
    }

    /// <summary>取指定类型的首条流程线（单实例场景流程用）。</summary>
    public T? GetFlowline<T>() where T : FlowLineNodeBase =>
        GetFlowlines<T>().OfType<T>().FirstOrDefault();

    protected override void OnInit()
    {
        var architecture = Architecture!;
        foreach (var line in CollectLines(this))
        {
            if (!_lines.TryGetValue(line.GetType(), out var list))
                _lines[line.GetType()] = list = new List<FlowLineNodeBase>();
            list.Add(line);

            line.InitializeLine(architecture);
        }
    }

    /// <summary>按场景树顺序收集全部后代流程线（父线先于其嵌套线）。</summary>
    private static IEnumerable<FlowLineNodeBase> CollectLines(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is FlowLineNodeBase line)
                yield return line;

            foreach (var nested in CollectLines(child))
                yield return nested;
        }
    }
}
