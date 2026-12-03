using Korlo.Core;
using Korlo.UnityGame;

namespace Korlo.Samples.MinimalDemo
{
    /// <summary>
    /// 示例装配入口：把示例自己的数据层挂进架构。
    /// <para>
    /// Utility（GameParams）由适配层按 Inspector 的 JSON 源自动装配，这里只需要管数据与模块——
    /// 模块来自 Inspector 的显式列表（见 README 第 2 步），数据在 <see cref="ConfigureArchitecture"/> 里直注册。
    /// </para>
    /// </summary>
    public sealed class DemoBootstrap : ArchitectureBootstrap
    {
        /// <summary>
        /// 场景模块注册之后、Initialize 之前：数据在这里先就位。
        /// 为什么不能放到模块 OnInit 里：核心的编排顺序是 Data → System → Module，
        /// 模块阶段才注册 Data 就违反了「数据先行」，系统初始化时会取不到数据。
        /// </summary>
        protected override void ConfigureArchitecture(IArchitecture architecture)
        {
            architecture.RegisterData(new CounterData());
            KorloLog.Info("[MinimalDemo] 数据层已注册：CounterData");
        }

        /// <summary>装配完成（Initialize 之后）：适合放一次性的启动动作。</summary>
        protected override void OnAssembled(IArchitecture architecture) =>
            KorloLog.Info("[MinimalDemo] 装配完成——点按钮加一，Console 可看到系统侧的事件与逐帧日志。");
    }
}
