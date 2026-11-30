using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>流程转换定义：目标状态 + 数据条件组（全部满足才允许转换；代码条件在流程状态侧同下标 AND 合并）。</summary>
    public sealed class FlowTransition<TState> where TState : struct, Enum
    {
        public TState ToState;

        /// <summary>数据条件组（AND）。</summary>
        public Condition[] Conditions = Array.Empty<Condition>();

        public FlowTransition(TState toState, params Condition[] conditions)
        {
            ToState = toState;
            Conditions = conditions;
        }
    }

    /// <summary>
    /// 流程状态契约：流程线的一个阶段。由流程线收集并注册进状态机；
    /// 状态语义由具体游戏决定（无普适清单——见框架设计文档 §9.3 方法论）。
    /// </summary>
    public interface IFlowState<TState> where TState : struct, Enum
    {
        /// <summary>本状态对应的枚举值。</summary>
        TState State { get; }

        /// <summary>转出转换定义（数据条件）；null/空 = 不自动转出（须手动 ChangeFlow）。</summary>
        FlowTransition<TState>[]? Transitions { get; }

        /// <summary>代码条件（与 Transitions 同下标 AND 合并；返回 false 阻止该转换）。</summary>
        Func<TState, TState, bool>[]? TransitionConditions { get; }

        void OnEnter();

        void OnExit();

        void OnUpdate();

        void OnLateUpdate();

        void OnFixedUpdate();
    }

    /// <summary>
    /// 流程线基类（无主体形态）：收集流程状态构建状态机，承载主动玩法
    /// （玩家信号对游戏主体的直接影响——见 §9.3 两层玩法论）。
    /// 转换双轨制：手动 <see cref="ChangeFlow"/> + 预配置数据条件（每帧轮询，数据一变下一帧即转）。
    /// 宿主（引擎适配层节点或纯 C# 装配）负责收集 IFlowState、按帧调用 Update/LateUpdate/FixedUpdate。
    /// </summary>
    public class FlowLineBase<TState> where TState : struct, Enum
    {
        protected StateMachine<TState, FlowLineBase<TState>> Machine { get; }

        /// <summary>初始状态（Build 完成后进入）。</summary>
        public TState InitialState { get; }

        public TState CurrentState => Machine.CurrentState;

        public FlowLineBase(TState initialState)
        {
            InitialState = initialState;
            Machine = new StateMachine<TState, FlowLineBase<TState>>(this, initialState);
        }

        /// <summary>
        /// 以收集好的流程状态集构建状态机（数据条件绑定到架构）并进入初始状态。
        /// </summary>
        /// <param name="states">流程状态（顺序无关，按 State 枚举注册）</param>
        /// <param name="architecture">数据条件解析用架构（null = 数据条件一律不满足）</param>
        public void Build(IEnumerable<IFlowState<TState>> states, IArchitecture? architecture)
        {
            foreach (var flow in states)
            {
                WireState(Machine, flow, architecture);
            }

            OnStart();
            ChangeFlow(InitialState);
        }

        /// <summary>手动转换（转换双轨制之代码轨）。</summary>
        public virtual void ChangeFlow(TState targetState) => Machine.ChangeState(targetState);

        /// <summary>逐帧驱动（状态机先查转换再回调当前状态——数据一变下一帧即转）。</summary>
        public void Update() => Machine.Update();

        /// <summary>逐帧后期驱动。</summary>
        public void LateUpdate() => Machine.LateUpdate();

        /// <summary>物理帧驱动。</summary>
        public void FixedUpdate() => Machine.FixedUpdate();

        /// <summary>状态机就绪后的初始化（进入初始状态前）。</summary>
        protected virtual void OnStart()
        {
        }

        private static void WireState(StateMachine<TState, FlowLineBase<TState>> machine,
            IFlowState<TState> flow, IArchitecture? architecture)
        {
            machine.AddState(flow.State, flow.OnEnter, flow.OnExit, flow.OnUpdate,
                flow.OnLateUpdate, flow.OnFixedUpdate);

            var transitions = flow.Transitions;
            if (transitions == null) return;

            var codeConditions = flow.TransitionConditions;
            for (var i = 0; i < transitions.Length; i++)
            {
                var transition = transitions[i];
                var idx = i;
                machine.AddTransition(flow.State, transition.ToState, _ =>
                {
                    var conditions = transition.Conditions;
                    if (conditions != null && architecture != null)
                    {
                        for (var j = 0; j < conditions.Length; j++)
                            if (!conditions[j].IsMet(architecture))
                                return false;
                    }

                    if (codeConditions != null && idx < codeConditions.Length && codeConditions[idx] != null)
                        return codeConditions[idx](flow.State, transition.ToState);

                    return true;
                });
            }
        }
    }

    /// <summary>
    /// 带玩法主体的流程线（主动玩法的主体行为状态机；主体可经子流程更换——见 §9.3）。
    /// 状态机以 <see cref="Actor"/> 为上下文；宿主在 <see cref="Build"/> 前设置 Actor。
    /// </summary>
    public class FlowLineBase<TState, TActor> where TState : struct, Enum where TActor : class
    {
        protected StateMachine<TState, TActor> Machine { get; }

        /// <summary>玩法主体（游戏实体——玩家化身/子玩法焦点；宿主装配）。</summary>
        public TActor? Actor { get; set; }

        /// <summary>初始状态（Build 完成后进入）。</summary>
        public TState InitialState { get; }

        public TState CurrentState => Machine.CurrentState;

        public FlowLineBase(TState initialState)
        {
            InitialState = initialState;
            Machine = new StateMachine<TState, TActor>(Actor!, initialState);
        }

        /// <summary>以收集好的流程状态集构建状态机并进入初始状态（Actor 须已设置）。</summary>
        public void Build(IEnumerable<IFlowState<TState>> states, IArchitecture? architecture)
        {
            foreach (var flow in states)
            {
                Machine.AddState(flow.State, flow.OnEnter, flow.OnExit, flow.OnUpdate,
                    flow.OnLateUpdate, flow.OnFixedUpdate);

                var transitions = flow.Transitions;
                if (transitions == null) continue;

                var codeConditions = flow.TransitionConditions;
                for (var i = 0; i < transitions.Length; i++)
                {
                    var transition = transitions[i];
                    var idx = i;
                    Machine.AddTransition(flow.State, transition.ToState, _ =>
                    {
                        var conditions = transition.Conditions;
                        if (conditions != null && architecture != null)
                        {
                            for (var j = 0; j < conditions.Length; j++)
                                if (!conditions[j].IsMet(architecture))
                                    return false;
                        }

                        if (codeConditions != null && idx < codeConditions.Length && codeConditions[idx] != null)
                            return codeConditions[idx](flow.State, transition.ToState);

                        return true;
                    });
                }
            }

            OnStart();
            ChangeFlow(InitialState);
        }

        /// <summary>手动转换。</summary>
        public virtual void ChangeFlow(TState targetState) => Machine.ChangeState(targetState);

        /// <summary>逐帧驱动（先查转换再回调当前状态）。</summary>
        public void Update() => Machine.Update();

        /// <summary>逐帧后期驱动。</summary>
        public void LateUpdate() => Machine.LateUpdate();

        /// <summary>物理帧驱动。</summary>
        public void FixedUpdate() => Machine.FixedUpdate();

        /// <summary>状态机就绪后的初始化（进入初始状态前）。</summary>
        protected virtual void OnStart()
        {
        }
    }
}
