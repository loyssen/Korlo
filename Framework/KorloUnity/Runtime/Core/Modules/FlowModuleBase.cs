using System;
namespace Korlo.Core
{

    /// <summary>
    /// 流程模块基类（纯 C# 形态）——收集流程线并统一驱动，对标 KFramework 的 FlowModule。
    /// 驱动逻辑在 <see cref="FlowModuleCore"/>（与 Unity 适配层的模块组件共用同一逻辑核）；
    /// 流程线的状态与转换语义在 <see cref="FlowLineBase{TState}"/>（数据条件 + 代码条件双轨）。
    /// </summary>
    public abstract class FlowModuleBase : ModuleBase
    {
        private readonly FlowModuleCore _core = new();

        /// <summary>驱动逻辑核（需要直接装配流程线时使用）。</summary>
        public FlowModuleCore Core => _core;

        /// <summary>挂入一条无主体的流程线（场景/系统流程）。</summary>
        protected void AddLine<TState>(FlowLineBase<TState> line) where TState : struct, Enum =>
            _core.AddLine(line);

        /// <summary>挂入一条带玩法主体的流程线（玩家/子玩法流程）。</summary>
        protected void AddLine<TState, TActor>(FlowLineBase<TState, TActor> line)
            where TState : struct, Enum where TActor : class =>
            _core.AddLine(line);

        /// <summary>已挂流程线条数（调试观测）。</summary>
        public int LineCount => _core.LineCount;

        /// <summary>逐帧驱动全部流程线（适配层在 Update 里调用）。</summary>
        public void UpdateLines() => _core.Update();

        /// <summary>晚帧驱动全部流程线。</summary>
        public void LateUpdateLines() => _core.LateUpdate();

        /// <summary>固定步长驱动全部流程线。</summary>
        public void FixedUpdateLines() => _core.FixedUpdate();
    }
}
