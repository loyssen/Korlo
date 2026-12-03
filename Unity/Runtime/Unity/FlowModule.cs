using System;
using Korlo.Core;
using UnityEngine;

namespace Korlo.UnityGame
{
    /// <summary>
    /// 流程模块组件（对应核心 <see cref="FlowModuleBase"/>，即 KFramework 的 FlowModule）。
    /// 容纳多条流程线（场景流程 + 每个玩家的游戏流程），三路驱动由本组件的
    /// Update / LateUpdate / FixedUpdate 统一转发。
    /// <para>流程线由游戏层构造并挂入（状态枚举各不同，无法在 Inspector 里序列化）。</para>
    /// </summary>
    public class FlowModule : Module
    {
        private readonly FlowModuleCore _core = new();

        /// <summary>已挂流程线条数（调试观测）。</summary>
        public int LineCount => _core.LineCount;

        /// <summary>挂入一条无主体的流程线（场景/系统流程）。</summary>
        public void AddFlowLine<TState>(FlowLineBase<TState> line) where TState : struct, Enum =>
            _core.AddLine(line);

        /// <summary>挂入一条带玩法主体的流程线（玩家/子玩法流程）。</summary>
        public void AddFlowLine<TState, TActor>(FlowLineBase<TState, TActor> line)
            where TState : struct, Enum where TActor : class =>
            _core.AddLine(line);

        private void Update() => _core.Update();

        private void LateUpdate() => _core.LateUpdate();

        private void FixedUpdate() => _core.FixedUpdate();
    }
}
