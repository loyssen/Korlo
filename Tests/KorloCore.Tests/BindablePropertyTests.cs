using Korlo.Core;

namespace KorloCore.Tests;

public class BindablePropertyTests
{
    [Fact]
    public void ValueChange_FiresWithNewValue()
    {
        var prop = new BindableProperty<int>(10);
        var received = new List<int>();
        prop.Register(received.Add);

        prop.Value = 20;

        Assert.Equal(new[] { 20 }, received);
    }

    [Fact]
    public void EqualValue_DoesNotFire()
    {
        var prop = new BindableProperty<string>("a");
        var count = 0;
        prop.Register(_ => count++);

        prop.Value = "a";

        Assert.Equal(0, count);
    }

    [Fact]
    public void SetValueWithoutEvent_SkipsNotification()
    {
        var prop = new BindableProperty<int>();
        var count = 0;
        prop.Register(_ => count++);

        prop.SetValueWithoutEvent(5);

        Assert.Equal(0, count);
        Assert.Equal(5, prop.Value);
    }

    [Fact]
    public void RegisterWithInitValue_FiresImmediatelyWithCurrent()
    {
        var prop = new BindableProperty<int>(42);
        var received = new List<int>();

        prop.RegisterWithInitValue(received.Add);

        Assert.Equal(new[] { 42 }, received);
    }

    [Fact]
    public void Comparers_AreInstanceLevel_NotShared()
    {
        // 回归：QF 的 Comparer 是静态全局，多实例互相污染；Korlo 为实例级
        var alwaysDifferent = new BindableProperty<string>("x", (a, b) => false);
        var defaultComparer = new BindableProperty<string>("x");

        var fireCountA = 0;
        var fireCountB = 0;
        alwaysDifferent.Register(_ => fireCountA++);
        defaultComparer.Register(_ => fireCountB++);

        alwaysDifferent.Value = "x"; // 比较器永不相等 → 触发
        defaultComparer.Value = "x"; // 默认比较器 → 相等不触发

        Assert.Equal(1, fireCountA);
        Assert.Equal(0, fireCountB);
    }

    [Fact]
    public void NullTransitions_FireOnlyOnChange()
    {
        var prop = new BindableProperty<string>("a");
        var received = new List<string?>();
        prop.Register(v => received.Add(v));

        prop.Value = null!;
        prop.Value = null!;
        prop.Value = "b";

        Assert.Equal(new string?[] { null, "b" }, received);
    }

    [Fact]
    public void IEasyEvent_NoArgRegister_FiresOnChange_WithoutRecursion()
    {
        // 回归：无参订阅形态曾实现为自触发，会无限递归
        var prop = new BindableProperty<int>();
        var count = 0;
        ((IEasyEvent)prop).Register(() => count++);

        prop.Value = 1;
        prop.Value = 2;

        Assert.Equal(2, count);
    }

    [Fact]
    public void UnRegister_StopsNotification()
    {
        var prop = new BindableProperty<int>();
        var count = 0;
        var un = prop.Register(_ => count++);

        un.UnRegister();
        prop.Value = 1;

        Assert.Equal(0, count);
    }
}
