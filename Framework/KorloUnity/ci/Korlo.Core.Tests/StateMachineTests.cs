using Korlo.Core;

namespace KorloCore.Tests;

public class StateMachineTests
{
    private enum State
    {
        Idle,
        Run,
        Jump,
    }

    private class Context
    {
        public bool WantRun;
        public bool WantJump;
    }

    [Fact]
    public void ChangeState_ExitOldBeforeEnterNew()
    {
        var log = new List<string>();
        var fsm = new StateMachine<State, Context>(new Context(), State.Idle);
        fsm.AddState(State.Idle, enter: () => log.Add("idle:enter"), exit: () => log.Add("idle:exit"));
        fsm.AddState(State.Run, enter: () => log.Add("run:enter"), exit: () => log.Add("run:exit"));

        fsm.ChangeState(State.Run);

        // 初始态从未进入过 → 不虚发 Exit（进入过的状态才触发）
        Assert.Equal(new[] { "run:enter" }, log);

        fsm.ChangeState(State.Idle); // Run 已进入 → 先 Exit
        fsm.ChangeState(State.Run);
        Assert.Equal(new[] { "run:enter", "run:exit", "idle:enter", "idle:exit", "run:enter" }, log);
    }

    [Fact]
    public void Update_TransitionCondition_MovesState()
    {
        var log = new List<string>();
        var context = new Context();
        var fsm = new StateMachine<State, Context>(context, State.Idle);
        fsm.AddState(State.Idle, update: () => log.Add("idle:update"));
        fsm.AddState(State.Run, enter: () => log.Add("run:enter"), update: () => log.Add("run:update"));
        fsm.AddTransition(State.Idle, State.Run, ctx => ctx.WantRun);

        context.WantRun = true;
        fsm.Update(); // 命中转换：进入 Run，本帧不再回调 Update

        Assert.Equal(new[] { "run:enter" }, log);

        fsm.Update(); // 条件不再影响（无 Run 出口转换），回调 Run 的 Update
        Assert.Equal(new[] { "run:enter", "run:update" }, log);
    }

    [Fact]
    public void Update_GlobalTransition_CheckedFirst_AndSkipsSelfTarget()
    {
        var log = new List<string>();
        var context = new Context();
        var fsm = new StateMachine<State, Context>(context, State.Idle);
        fsm.AddState(State.Idle, update: () => log.Add("idle:update"));
        fsm.AddState(State.Jump, enter: () => log.Add("jump:enter"));

        // 全局转换目标是当前态：跳过（不重复换态）
        fsm.AddGlobalTransition(State.Idle, ctx => true);
        fsm.Update();
        Assert.Equal(new[] { "idle:update" }, log);

        // 全局转换优先于普通转换
        fsm.AddGlobalTransition(State.Jump, ctx => ctx.WantJump);
        fsm.AddTransition(State.Idle, State.Run, ctx => ctx.WantRun);
        context.WantJump = true;
        context.WantRun = true;
        fsm.Update();
        Assert.Equal(new[] { "idle:update", "jump:enter" }, log);
    }

    [Fact]
    public void LateAndFixedUpdate_InvokeWithoutTransitionCheck()
    {
        var log = new List<string>();
        var fsm = new StateMachine<State, Context>(new Context(), State.Idle);
        fsm.AddState(State.Idle,
            update: () => log.Add("update"),
            lateUpdate: () => log.Add("late"),
            fixedUpdate: () => log.Add("fixed"));

        fsm.LateUpdate();
        fsm.FixedUpdate();

        Assert.Equal(new[] { "late", "fixed" }, log);
    }

    [Fact]
    public void AddState_SameStateTwice_CombinesCallbacks()
    {
        var count = 0;
        var fsm = new StateMachine<State, Context>(new Context(), State.Idle);
        fsm.AddState(State.Idle, update: () => count++);
        fsm.AddState(State.Idle, update: () => count++);

        fsm.Update();

        Assert.Equal(2, count);
    }

    [Fact]
    public void UnregisteredState_TransitionIsSafeSilent()
    {
        var fsm = new StateMachine<State, Context>(new Context(), State.Idle);
        fsm.AddTransition(State.Idle, State.Jump, ctx => true); // Jump 未注册

        fsm.Update(); // 换到未注册态：不抛异常，无回调

        Assert.Equal(State.Jump, fsm.CurrentState);
    }

    [Fact]
    public void FluentApi_ChainsAndClearState()
    {
        var fsm = new StateMachine<State, Context>(new Context(), State.Idle);
        var same = fsm
            .AddState(State.Idle)
            .AddTransition(State.Idle, State.Run, ctx => true)
            .AddGlobalTransition(State.Jump, ctx => false);

        Assert.Same(fsm, same);

        same.ClearState();
        same.Update(); // 清空后无转换，停在 Idle
        Assert.Equal(State.Idle, fsm.CurrentState);
    }
}
