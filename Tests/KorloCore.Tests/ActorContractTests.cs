using Korlo.Core;

namespace KorloCore.Tests;

public class ActorContractTests
{
    private sealed class Data : ActorData
    {
        public int Hp;
        public List<int> Values = new();
    }

    [Fact]
    public void RestorePreservesInstanceIdentityAndTemplate()
    {
        var template = new Data { Id = "template", Hp = 20, Values = new() { 3 } };
        var instance = new Data { Id = "instance" };
        var binding = new ActorBinding<Data>();
        binding.Bind(template, instance, static (source, target) =>
        {
            target.Id = source.Id;
            target.Hp = source.Hp;
            target.Values.Clear();
            target.Values.AddRange(source.Values);
        });
        binding.Restore();
        Assert.Same(instance, binding.Data);
        binding.Data.Hp = 0;
        binding.Data.Values[0] = 9;
        Assert.Equal(20, template.Hp);
        Assert.Equal(3, template.Values[0]);
        binding.Restore();
        Assert.Equal("instance", instance.Id);
        Assert.Equal(20, instance.Hp);
        Assert.Equal(3, instance.Values[0]);
    }

    [Fact]
    public void UnboundAndSharedTemplateAreRejected()
    {
        var binding = new ActorBinding<Data>();
        Assert.Throws<InvalidOperationException>(() => binding.Restore());
        var data = new Data();
        Assert.Throws<ArgumentException>(() => binding.Bind(data, data, static (_, _) => { }));
    }

    [Fact]
    public void EarlyReturnCancelsWithoutFeedbackAndReuseRejectsOldCallback()
    {
        var life = new PawnLifetime();
        life.Begin();
        var old = life.Version;
        life.End();
        Assert.False(life.TryTrigger(old, 0));
        life.Begin();
        Assert.False(life.TryTrigger(old, 0));
        Assert.True(life.TryTrigger(life.Version, 0));
        Assert.False(life.TryTrigger(life.Version, 0));
        Assert.True(life.TryTrigger(life.Version, 1));
    }

    [Fact]
    public void ReturnDoesNotRollBackPastFeedbackOrExecuteFutureFeedback()
    {
        var life = new PawnLifetime();
        life.Begin();
        var hp = 10;
        if (life.TryTrigger(life.Version, 0)) hp -= 3;
        life.End();
        if (life.TryTrigger(life.Version, 1)) hp -= 5;
        Assert.Equal(7, hp);
    }

    [Fact]
    public void ReturnUnsubscribesEvenIfAnotherCleanupFails()
    {
        var life = new PawnLifetime();
        var count = 0;
        life.Begin();
        life.Track(new CustomUnRegister(() => throw new Exception("failure")));
        life.Track(new CustomUnRegister(() => count++));
        Assert.Throws<AggregateException>(() => life.End());
        Assert.False(life.IsActive);
        Assert.Equal(1, count);
        life.End();
        Assert.Equal(1, count);
        life.Begin();
        Assert.Throws<InvalidOperationException>(() => life.Begin());
    }

    private sealed class Effect : IQueuedEffect
    {
        public PawnLifetime Life { get; } = new();
        public ulong PlaybackVersion => Life.Version;
        public bool IsEffectCancelled => !Life.IsActive;
        public bool IsEffectReady => true;
        public bool IsEffectEnded => false;
        public int Plays;
        public void Play() => Plays++;
        public void SetActive(bool active) { }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void QueueDiscardsOldLeaseBeforeOrDuringPlayback(bool started)
    {
        var queue = new EffectQueue();
        var effect = new Effect();
        effect.Life.Begin();
        queue.Enqueue(effect);
        if (started) queue.Tick();
        effect.Life.End();
        effect.Life.Begin();
        queue.Tick();
        Assert.Equal(0, queue.Count);
        Assert.Equal(started ? 1 : 0, effect.Plays);
        queue.Enqueue(effect);
        queue.Tick();
        Assert.Equal(started ? 2 : 1, effect.Plays);
    }

    [Fact]
    public void WarmFeedbackChecksDoNotAllocate()
    {
        var life = new PawnLifetime();
        for (var i = 0; i < 100; i++) { life.Begin(); life.TryTrigger(life.Version, 0); life.End(); }
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++) { life.Begin(); life.TryTrigger(life.Version, 0); life.End(); }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
