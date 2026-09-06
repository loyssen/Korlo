using Korlo.Core;

namespace KorloCore.Tests;

public class ViewModuleCoreTests
{
    private class FakeView : IView
    {
        public bool IsOpenState { get; set; }
        public int PlayerId { get; set; }
        public readonly List<string> Log = new();

        public void OnOpen() => Log.Add("open");
        public void OnShow() => Log.Add("show");
        public void OnClose() => Log.Add("close");
        public void OnHide() => Log.Add("hide");
    }

    private class FakeViewB : FakeView
    {
    }

    [Fact]
    public void Lifecycle_ClosedOpenOpens_ShownReopen_ClosedCloseHides()
    {
        var registry = new ViewModuleCore();
        var view = new FakeView();
        registry.Register(view);

        registry.Open(typeof(FakeView));  // Closed → Open
        Assert.Equal(new[] { "open" }, view.Log);
        Assert.True(view.IsOpenState);

        registry.Open(typeof(FakeView));  // Open → Show
        Assert.Equal(new[] { "open", "show" }, view.Log);

        registry.Close(typeof(FakeView)); // Open → Close
        Assert.Equal(new[] { "open", "show", "close" }, view.Log);
        Assert.False(view.IsOpenState);

        registry.Close(typeof(FakeView)); // Closed → Hide
        Assert.Equal(new[] { "open", "show", "close", "hide" }, view.Log);
    }

    [Fact]
    public void PlayerZone_KeyedByTypeAndPlayerId()
    {
        var registry = new ViewModuleCore();
        var p1 = new FakeView { PlayerId = 1 };
        var p2 = new FakeViewB { PlayerId = 2 };
        registry.Register(p1);
        registry.Register(p2);

        Assert.Same(p1, registry.Get(typeof(FakeView), 1));
        Assert.Same(p2, registry.Get(typeof(FakeViewB), 2));
        Assert.Null(registry.Get(typeof(FakeView), 2)); // 键不互通
    }

    [Fact]
    public void IsOpen_TracksState()
    {
        var registry = new ViewModuleCore();
        registry.Register(new FakeView());

        Assert.False(registry.IsOpen(typeof(FakeView)));
        registry.Open(typeof(FakeView));
        Assert.True(registry.IsOpen(typeof(FakeView)));
        registry.Close(typeof(FakeView));
        Assert.False(registry.IsOpen(typeof(FakeView)));
    }
}

public class EffectQueueTests
{
    private class FakeEffect : IQueuedEffect
    {
        public int Activations;
        public int Plays;
        public bool Ready = true;
        public bool Ended;

        public bool IsEffectReady => Ready;
        public bool IsEffectEnded => Ended;
        public void Play() => Plays++;
        public void SetActive(bool active)
        {
            if (active) Activations++;
        }
    }

    [Fact]
    public void Enqueue_PlaysHeadInOrder_NextWaitsUntilEnd()
    {
        var queue = new EffectQueue();
        var first = new FakeEffect();
        var second = new FakeEffect();

        queue.Enqueue(first);
        queue.Enqueue(second);

        queue.Tick(); // 队首 ready → 显示+播放
        Assert.Equal(1, first.Plays);
        Assert.Equal(0, second.Plays);

        first.Ended = true;
        queue.Tick(); // 出队
        Assert.Equal(1, queue.Count);

        queue.Tick(); // second 播
        Assert.Equal(1, second.Plays);
    }

    [Fact]
    public void NotReady_DoesNotPlay()
    {
        var queue = new EffectQueue();
        var effect = new FakeEffect { Ready = false };
        queue.Enqueue(effect);

        queue.Tick();

        Assert.Equal(0, effect.Plays);
    }

    [Fact]
    public void PlayingHead_NotReplayedEachTick()
    {
        // 回归：每帧重复 Play 会把特效计时反复清零 → 永不结束 → 队列死锁
        var queue = new EffectQueue();
        var effect = new FakeEffect();
        queue.Enqueue(effect);

        queue.Tick();
        queue.Tick();
        queue.Tick(); // 播放中：不再重播

        Assert.Equal(1, effect.Plays);
    }

    [Fact]
    public void StaleHead_EndedBeforePlay_IsDropped()
    {
        // 池复用未重置计时的特效入队即已结束：直接丢弃出队，不播放
        var queue = new EffectQueue();
        var stale = new FakeEffect { Ended = true };
        var next = new FakeEffect();
        queue.Enqueue(stale);
        queue.Enqueue(next);

        queue.Tick(); // stale 被丢弃
        queue.Tick(); // next 正常播放

        Assert.Equal(0, stale.Plays);
        Assert.Equal(1, next.Plays);
    }
}
