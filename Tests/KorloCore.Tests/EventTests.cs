using Korlo.Core;

namespace KorloCore.Tests;

public struct PingEvent
{
    public int Payload;
}

public class EventTests
{
    [Fact]
    public void Register_Send_Unregister_Flow()
    {
        var system = new TypeEventSystem();
        var received = new List<int>();
        system.Register<PingEvent>(e => received.Add(e.Payload));

        system.Send(new PingEvent { Payload = 1 });
        system.Send(new PingEvent { Payload = 2 });

        Assert.Equal(new[] { 1, 2 }, received);
    }

    [Fact]
    public void UnRegister_CancelsSubscription()
    {
        var system = new TypeEventSystem();
        var received = new List<int>();
        var unRegister = system.Register<PingEvent>(e => received.Add(e.Payload));

        unRegister.UnRegister();
        system.Send(new PingEvent { Payload = 1 });

        Assert.Empty(received);
    }

    [Fact]
    public void Send_NoSubscriber_IsSafe()
    {
        var system = new TypeEventSystem();
        system.Send(new PingEvent());
    }

    [Fact]
    public void MultipleSubscribers_AllReceive()
    {
        var system = new TypeEventSystem();
        var a = 0;
        var b = 0;
        system.Register<PingEvent>(e => a = e.Payload);
        system.Register<PingEvent>(e => b = e.Payload);

        system.Send(new PingEvent { Payload = 7 });

        Assert.Equal(7, a);
        Assert.Equal(7, b);
    }

    [Fact]
    public void ArchitectureEvent_RegisterAndSend()
    {
        var arch = new Architecture();
        var received = new List<int>();
        arch.RegisterEvent<PingEvent>(e => received.Add(e.Payload));

        arch.SendEvent(new PingEvent { Payload = 3 });
        arch.SendEvent<PingEvent>(); // 无参形态：走 new()

        Assert.Equal(2, received.Count);
    }

    [Fact]
    public void EasyEvent_NoArg_RegisterTriggerUnregister()
    {
        var evt = new EasyEvent();
        var count = 0;
        var un = evt.Register(() => count++);

        evt.Trigger();
        un.UnRegister();
        evt.Trigger();

        Assert.Equal(1, count);
    }

    [Fact]
    public void EasyEvent_RegisterWithACall_FiresImmediately()
    {
        var evt = new EasyEvent();
        var count = 0;

        evt.RegisterWithACall(() => count++);

        Assert.Equal(1, count);
    }

    [Fact]
    public void CustomUnRegister_IsIdempotent()
    {
        var count = 0;
        var un = new CustomUnRegister(() => count++);

        un.UnRegister();
        un.UnRegister();

        Assert.Equal(1, count);
    }

    [Fact]
    public void UnRegisterList_BatchCancellation()
    {
        var host = new UnregisterHost();
        var count = 0;
        var arch = new Architecture();

        arch.RegisterEvent<PingEvent>(_ => count++).AddToUnregisterList(host);
        arch.RegisterEvent<PingEvent>(_ => count++).AddToUnregisterList(host);

        arch.SendEvent(new PingEvent());
        Assert.Equal(2, count);

        host.UnRegisterAll();
        arch.SendEvent(new PingEvent());
        Assert.Equal(2, count);
    }

    private class UnregisterHost : IUnRegisterList
    {
        public List<IUnRegister> UnregisterList { get; } = new();
    }
}
