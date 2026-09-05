using Korlo.Core;

namespace KorloCore.Tests;

public class FastListTests
{
    [Fact]
    public void Add_Count_Indexer()
    {
        var list = new FastList<int>();
        list.Add(10);
        list.Add(20);
        list.Add(30);

        Assert.Equal(3, list.Count);
        Assert.Equal(20, list[1]);
    }

    [Fact]
    public void RemoveAt_SwapsLastElement_OrderNotPreserved()
    {
        var list = new FastList<int> { 10, 20, 30, 40 };

        list.RemoveAt(1); // 末尾 40 交换到位置 1

        Assert.Equal(3, list.Count);
        Assert.Equal(40, list[1]);
        Assert.DoesNotContain(20, list);
    }

    [Fact]
    public void Remove_ByElement_ReturnsTrueOnce()
    {
        var list = new FastList<string> { "a", "b" };

        Assert.True(list.Remove("a"));
        Assert.False(list.Remove("a"));
        Assert.Single(list);
    }

    [Fact]
    public void Indexer_OutOfBounds_Throws()
    {
        var list = new FastList<int> { 1 };

        Assert.Throws<ArgumentOutOfRangeException>(() => list[1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => list[-1]);
    }

    [Fact]
    public void Find_FindAll_RemoveAll()
    {
        var list = new FastList<int> { 1, 2, 3, 4, 5 };

        Assert.Equal(3, list.Find(x => x % 3 == 0));
        Assert.Equal(new[] { 2, 4 }, list.FindAll(x => x % 2 == 0));
        Assert.Equal(2, list.RemoveAll(x => x % 2 == 0));
        // 无序列表：删除位由末尾元素交换覆盖（i=3 的 4 被 5 换位，i=1 的 2 被 3 换位）
        Assert.Equal(new[] { 1, 5, 3 }, list);
    }

    [Fact]
    public void Contains_IndexOf()
    {
        var list = new FastList<int> { 7, 8, 9 };

        Assert.True(list.Contains(8));
        Assert.Equal(1, list.IndexOf(8));
        Assert.Equal(-1, list.IndexOf(99));
    }

    [Fact]
    public void Enumeration_ThrowsWhenModified()
    {
        var list = new FastList<int> { 1, 2, 3 };

        Assert.Throws<InvalidOperationException>(() =>
        {
            foreach (var _ in list)
                list.Add(99);
        });
    }

    [Fact]
    public void Clear_ResetsCount()
    {
        var list = new FastList<int> { 1, 2, 3 };
        list.Clear();
        Assert.Equal(0, list.Count);
    }

    [Fact]
    public void ToFastList_Extension()
    {
        var list = new[] { 1, 2, 3 }.ToFastList();

        Assert.IsType<FastList<int>>(list);
        Assert.Equal(3, list.Count);
    }
}
