using Korlo.Core;
using Korlo.Unity;

namespace Korlo.Samples.MinimalDemo
{
    /// <summary>
    /// 示例模块：计数器玩法所在的能力集合。
    /// <para>
    /// 子级系统来自 Inspector 的显式列表（README 第 2 步：把 CounterSystem 拖进本模块的系统列表），
    /// 因此这里不需要写任何「收集子节点」的代码——模块只负责自己领域的初始化。
    /// </para>
    /// </summary>
    public sealed class CounterModule : ModuleNode
    {
        /// <summary>子级系统全部注册（并已各自初始化）之后触发。</summary>
        protected override void OnInit() =>
            KorloLog.Info($"[MinimalDemo] CounterModule 就绪：子级系统 {ChildSystems.Count} 个");

        /// <summary>架构反初始化时触发（逆序，晚于子级系统的 Deinit 之前/之后取决于注册顺序）。</summary>
        protected override void OnDeinit() => KorloLog.Info("[MinimalDemo] CounterModule 注销");
    }
}
