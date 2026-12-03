using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>
    /// 流程驱动逻辑核（引擎无关）：持有多条流程线的三路驱动委托并统一转发。
    /// 一个宿主可以同时挂多条流程线（场景流程 + 每个玩家的游戏流程），
    /// 它们的状态枚举各不相同，因此这里按「择出的委托」持有而不是泛型清单——
    /// 零反射，也不强迫所有流程共用一个 TState。
    /// </summary>
    public class FlowModuleCore
    {
        private readonly List<Action> _update = new();
        private readonly List<Action> _lateUpdate = new();
        private readonly List<Action> _fixedUpdate = new();

        /// <summary>已挂流程线条数（调试观测）。</summary>
        public int LineCount => _update.Count;

        /// <summary>挂入一条无主体的流程线（场景/系统流程）。</summary>
        public void AddLine<TState>(FlowLineBase<TState> line) where TState : struct, Enum
        {
            if (line == null) throw new ArgumentNullException(nameof(line));
            _update.Add(line.Update);
            _lateUpdate.Add(line.LateUpdate);
            _fixedUpdate.Add(line.FixedUpdate);
        }

        /// <summary>挂入一条带玩法主体的流程线（玩家/子玩法流程）。</summary>
        public void AddLine<TState, TActor>(FlowLineBase<TState, TActor> line)
            where TState : struct, Enum where TActor : class
        {
            if (line == null) throw new ArgumentNullException(nameof(line));
            _update.Add(line.Update);
            _lateUpdate.Add(line.LateUpdate);
            _fixedUpdate.Add(line.FixedUpdate);
        }

        /// <summary>逐帧驱动全部流程线。</summary>
        public void Update()
        {
            for (var i = 0; i < _update.Count; i++) _update[i]();
        }

        /// <summary>晚帧驱动全部流程线。</summary>
        public void LateUpdate()
        {
            for (var i = 0; i < _lateUpdate.Count; i++) _lateUpdate[i]();
        }

        /// <summary>固定步长驱动全部流程线。</summary>
        public void FixedUpdate()
        {
            for (var i = 0; i < _fixedUpdate.Count; i++) _fixedUpdate[i]();
        }
    }
}
