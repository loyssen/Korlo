using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>
    /// 轻量状态机。状态用 struct 枚举表达，上下文由构造注入；
    /// <see cref="Update"/> 先检查转换（全局转换优先、目标等于当前态时跳过）再回调当前状态；
    /// <see cref="ChangeState"/> 先 Exit 旧态再 Enter 新态。
    /// </summary>
    public class StateMachine<TState, TContext> where TState : struct, Enum
    {
        private sealed class State
        {
            public TState Name;
            public Action? Enter;
            public Action? Exit;
            public Action? Update;
            public Action? LateUpdate;
            public Action? FixedUpdate;

            /// <summary>是否已进入（未进入过的状态不触发 Exit——修正 Unity 版初始态被虚发 Exit 的怪癖）。</summary>
            public bool Entered;
        }

        private sealed class Transition
        {
            public TState From;
            public TState To;
            public Func<TContext, bool> Condition = default!;
        }

        private readonly Dictionary<TState, State> _states = new();
        private readonly List<Transition> _globalTransitions = new();
        private readonly Dictionary<TState, List<Transition>> _transitions = new();

        private TContext _context = default!;
        private TState _currentState;

        private TState _runningTState;
        private State? _runningState;

        public TState CurrentState => _currentState;

        public StateMachine(TContext context, TState initialState)
        {
            _context = context;
            _currentState = initialState;
        }

        /// <summary>空构造（上下文稍后经首次使用前的装配补齐；状态回调前必须完成装配）。</summary>
        public StateMachine() { }

        /// <summary>重设上下文与初始状态（复用实例时使用）。</summary>
        public StateMachine<TState, TContext> Reset(TContext context, TState initialState)
        {
            _context = context;
            _currentState = initialState;
            _runningTState = default;
            _runningState = null;
            return this;
        }

        public StateMachine<TState, TContext> ClearState()
        {
            _states.Clear();
            _globalTransitions.Clear();
            _transitions.Clear();
            return this;
        }

        public StateMachine<TState, TContext> AddState(TState state,
            Action? enter = null, Action? exit = null, Action? update = null,
            Action? lateUpdate = null, Action? fixedUpdate = null)
        {
            if (_states.TryGetValue(state, out var existing))
            {
                existing.Enter += enter;
                existing.Exit += exit;
                existing.Update += update;
                existing.LateUpdate += lateUpdate;
                existing.FixedUpdate += fixedUpdate;
            }
            else
            {
                _states[state] = new State
                {
                    Name = state,
                    Enter = enter,
                    Exit = exit,
                    Update = update,
                    LateUpdate = lateUpdate,
                    FixedUpdate = fixedUpdate,
                };
            }

            return this;
        }

        public StateMachine<TState, TContext> AddTransition(TState from, TState to,
            Func<TContext, bool> condition)
        {
            if (!_transitions.TryGetValue(from, out var list))
            {
                list = new List<Transition>();
                _transitions[from] = list;
            }

            list.Add(new Transition { From = from, To = to, Condition = condition });
            return this;
        }

        public StateMachine<TState, TContext> AddGlobalTransition(TState to,
            Func<TContext, bool> condition)
        {
            _globalTransitions.Add(new Transition { To = to, Condition = condition });
            return this;
        }

        public void ChangeState(TState newState)
        {
            if (_states.TryGetValue(_currentState, out var current) && current.Entered)
                current.Exit?.Invoke();

            _currentState = newState;
            _runningTState = newState;
            _runningState = _states.TryGetValue(newState, out var next) ? next : null;
            if (_runningState != null)
            {
                _runningState.Entered = true;
                _runningState.Enter?.Invoke();
            }
        }

        /// <summary>逐帧驱动：全局/当前态转换检查优先，命中即换态并结束本帧回调。</summary>
        public void Update()
        {
            foreach (var transition in _globalTransitions)
            {
                if (transition.Condition(_context) && !_currentState.Equals(transition.To))
                {
                    ChangeState(transition.To);
                    return;
                }
            }

            if (_transitions.TryGetValue(_currentState, out var transitions))
            {
                foreach (var transition in transitions)
                {
                    if (transition.Condition(_context))
                    {
                        ChangeState(transition.To);
                        return;
                    }
                }
            }

            ResolveRunningState()?.Update?.Invoke();
        }

        /// <summary>逐帧后期驱动（不做转换检查）。</summary>
        public void LateUpdate() => ResolveRunningState()?.LateUpdate?.Invoke();

        /// <summary>物理帧驱动（不做转换检查）。</summary>
        public void FixedUpdate() => ResolveRunningState()?.FixedUpdate?.Invoke();

        private State? ResolveRunningState() =>
            _runningState ?? (_states.TryGetValue(_currentState, out var state) ? state : null);
    }
}
