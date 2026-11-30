using Korlo.Core;

namespace KorloCore.Tests;

public class ConstraintsPropertyTests
{
    [Fact]
    public void OutOfRangeWrite_RejectedEntirely_ValueStays()
    {
        var prop = new ConstraintsProperty<int>(50);
        prop.AddConstraints(v => v is >= 0 and <= 100);

        prop.Value = 150;

        Assert.Equal(50, prop.Value);
    }

    [Fact]
    public void ValidWrite_Applies_AndFiresCallback()
    {
        var received = new List<int>();
        var prop = new ConstraintsProperty<int>(10);
        prop.AddConstraints(v => v >= 0);
        prop.Register(received.Add);

        prop.Value = 20;

        Assert.Equal(20, prop.Value);
        Assert.Equal(new[] { 20 }, received);
    }

    [Fact]
    public void RejectedWrite_DoesNotFireCallback()
    {
        var fired = 0;
        var prop = new ConstraintsProperty<int>(10);
        prop.AddConstraints(v => v < 100);
        prop.Register(_ => fired++);

        prop.Value = 200;

        Assert.Equal(0, fired);
    }

    [Fact]
    public void NoConstraint_AcceptsEverything()
    {
        var prop = new ConstraintsProperty<int>(1);

        prop.Value = int.MaxValue;

        Assert.Equal(int.MaxValue, prop.Value);
    }
}

public class RealtimeSumPropertyTests
{
    [Fact]
    public void ValueAndAdd_TrackIncrement()
    {
        var prop = new RealtimeSumProperty<int>();
        prop.Value = 10;
        Assert.Equal(10, prop.LastestIncrement);

        prop.Add(5);
        Assert.Equal(15, prop.Value);
        Assert.Equal(5, prop.LastestIncrement);
    }

    [Fact]
    public void Snapshots_AndRangeQuery()
    {
        var prop = new RealtimeSumProperty<int>(timeScale: 1, maxHistoryHours: 1);
        prop.Value = 10;          // 快照[0]=10（首帧）
        prop.Tick(1f);            // 快照[1]=10
        prop.Value = 20;
        prop.Tick(1f);            // 快照[2]=20

        Assert.Equal(10, prop[2]);        // 近 2 秒增量：20-10
        Assert.Equal(5.0, prop.GetAveInPreTime(2), precision: 6); // 10/2 秒
    }

    [Fact]
    public void ClearSum_ResetsEverything()
    {
        var prop = new RealtimeSumProperty<int>();
        prop.Value = 10;
        prop.Add(5);
        prop.Tick(1f);

        prop.ClearSum();

        Assert.Equal(0, prop.Value);
        Assert.Equal(0, prop.LastestIncrement);
        Assert.Equal(0, prop[10]); // 无快照可查
    }

    [Fact]
    public void ChangedCallback_FiresOnEveryWrite()
    {
        var values = new List<int>();
        var prop = new RealtimeSumProperty<int>();
        prop.Register(values.Add);

        prop.Value = 1;
        prop.Add(2);

        Assert.Equal(new[] { 1, 3 }, values);
    }
}

public class WrappedDictionaryTests
{
    [Fact]
    public void MissingKey_WithGenerator_CreatesAndCaches()
    {
        var dict = new WrappedDictionary<string, List<int>>(() => new List<int>());

        dict["a"].Add(1);
        dict["a"].Add(2);

        Assert.Single(dict.Keys);
        Assert.Equal(new[] { 1, 2 }, dict["a"]);
    }

    [Fact]
    public void MissingKey_WithoutGenerator_ReturnsDefault()
    {
        var dict = new WrappedDictionary<string, object?>();

        Assert.Null(dict["missing"]);
        Assert.False(dict.HasKey("missing")); // 未缓存
    }

    [Fact]
    public void SetOverwrites_GetReturns()
    {
        var dict = new WrappedDictionary<string, int>();
        dict["k"] = 1;
        dict["k"] = 2;

        Assert.Equal(2, dict["k"]);
        Assert.True(dict.HasKey("k"));
        Assert.True(dict.TryGet("k", out var v));
        Assert.Equal(2, v);
    }

    [Fact]
    public void Remove_AndClear()
    {
        var dict = new WrappedDictionary<string, int> { ["a"] = 1, ["b"] = 2 };

        Assert.True(dict.Remove("a"));
        Assert.False(dict.Remove("a"));
        Assert.Equal(1, dict.Count);

        dict.Clear();
        Assert.Equal(0, dict.Count);
    }
}
