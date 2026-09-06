using Korlo.Core;

namespace KorloCore.Tests;

/// <summary>容器语义测试：模板/实例双字典、类型索引含子类口径、懒灌装、安全释放、主从角色。</summary>
public class GameplayDataTests
{
    private class FishData : ActorData
    {
    }

    private class SharkData : FishData
    {
    }

    private class BubbleData : ActorData
    {
    }

    [Fact]
    public void Template_RegisterGetRemove_OverwriteReplacesIndex()
    {
        var data = new GameplayData();
        var fish1 = new FishData { Id = "1001", Name = "小丑鱼" };
        var fish2 = new FishData { Id = "1001", Name = "小丑鱼改" };

        data.RegisterTemplate(fish1);
        data.RegisterTemplate(fish2); // 同 Id 覆盖

        Assert.True(data.HasTemplate("1001"));
        Assert.Same(fish2, data.GetTemplate("1001"));
        Assert.Single(data.GetTemplates<FishData>()); // 索引不留旧条目

        Assert.True(data.UnregisterTemplate("1001"));
        Assert.False(data.HasTemplate("1001"));
        Assert.False(data.UnregisterTemplate("1001")); // 再注销：键不存在
        Assert.Empty(data.GetTemplates<FishData>());
    }

    [Fact]
    public void TypedQuery_SubclassIncluded()
    {
        var data = new GameplayData();
        var shark = new SharkData { Id = "2001" };

        data.RegisterTemplate(shark);

        // 声明基类查询含子类（IsAssignableFrom 口径）
        Assert.Single(data.GetTemplates<FishData>());
        Assert.Single(data.GetTemplates<SharkData>());
        Assert.True(data.HasAny<FishData>());
        Assert.False(data.HasAny<BubbleData>());
    }

    [Fact]
    public void Instance_RegisterUnregister_AllTracksById()
    {
        var data = new GameplayData();
        var fish = new FishData { Id = "9001" };

        data["9001"] = fish;
        Assert.Single(data.GetAll<FishData>());
        Assert.Same(fish, data["9001"]);

        var fish2 = new FishData { Id = "9001" }; // 同 Id 覆盖注册
        data["9001"] = fish2;
        Assert.Single(data.GetAll<FishData>());
        Assert.Same(fish2, data["9001"]);

        Assert.True(data.UnregisterInstance("9001"));
        Assert.Empty(data.GetAll<FishData>());
    }

    [Fact]
    public void LazyFill_RunsOnce_ResetByRelease()
    {
        var data = new GameplayData();
        var count = 0;
        data.RegisterLazyFill<FishData>(() =>
        {
            count++;
            data.RegisterTemplate(new FishData { Id = "3001" });
        });

        Assert.True(data.EnsureLoaded<FishData>());
        Assert.Equal(1, count);

        data.EnsureLoaded<FishData>(); // 已有数据直接通过
        Assert.Equal(1, count);

        Assert.True(data.TryRelease<FishData>());
        Assert.True(data.EnsureLoaded<FishData>()); // 释放后标记复位 → 重灌
        Assert.Equal(2, count);
    }

    [Fact]
    public void EnsureLoaded_NoDataNoFiller_ReturnsFalse()
    {
        var data = new GameplayData();
        Assert.False(data.EnsureLoaded<BubbleData>());
    }

    [Fact]
    public void TryRelease_BlockedByLiveInstance()
    {
        var data = new GameplayData();
        data.RegisterTemplate(new FishData { Id = "4001" });
        data["4001"] = new FishData { Id = "4001" }; // 场上活物体

        Assert.False(data.TryRelease<FishData>()); // 拒绝

        data.UnregisterInstance("4001"); // 先回收
        Assert.True(data.TryRelease<FishData>());
        Assert.False(data.HasTemplate("4001"));
        Assert.False(data.HasAny<FishData>());
    }

    [Fact]
    public void TryRelease_InternalOverload_CollectsRemovedIds()
    {
        var data = new GameplayData();
        data.RegisterTemplate(new FishData { Id = "5001" });
        data.RegisterTemplate(new SharkData { Id = "5002" });

        var removed = new List<string>();
        Assert.True(data.TryRelease(typeof(FishData), removed));

        Assert.Equal(new[] { "5001", "5002" }, removed); // 含子类一并移除
    }

    [Fact]
    public void Slave_RejectsAllWriteEntrances()
    {
        var errors = new List<string>();
        KorloLog.ErrorSink = m => errors.Add(m);
        try
        {
            var slave = GameplayData.CreateSlave();

            slave.RegisterTemplate(new FishData { Id = "6001" });
            slave.UnregisterTemplate("x");
            slave.InitData(Array.Empty<FishData>());
            slave["6001"] = new FishData { Id = "6001" };
            slave.UnregisterInstance("x");
            slave.TryRelease<FishData>();

            Assert.False(slave.HasTemplate("6001")); // 写全部被拒
            Assert.True(errors.Count >= 6); // 每次拒绝都有诊断日志
        }
        finally
        {
            KorloLog.ErrorSink = m => Console.WriteLine(m);
        }
    }

    [Fact]
    public void Slave_InstanceQueryById_IsRejected()
    {
        var errors = new List<string>();
        KorloLog.ErrorSink = m => errors.Add(m);
        try
        {
            var slave = GameplayData.CreateSlave();
            Assert.Null(slave["any"]); // DataDict 约定为空，读也拒绝
            Assert.Single(errors);
        }
        finally
        {
            KorloLog.ErrorSink = m => Console.WriteLine(m);
        }
    }

    private class DomainWithTwoPlayers : GameplayData
    {
        public DomainWithTwoPlayers() => PlayerCount.Value = 2;
    }

    [Fact]
    public void PlayerSlots_ZeroIsGlobal_PlusPlayers_BoundsThrow()
    {
        var arch = new Architecture();
        var domain = new DomainWithTwoPlayers();
        arch.RegisterData(domain);
        arch.Initialize();

        // [0]=全局 + PlayerCount 个玩家
        Assert.NotNull(domain[0]);
        Assert.NotNull(domain[1]);
        Assert.NotNull(domain[2]);
        Assert.Throws<IndexOutOfRangeException>(() => domain[3]);
        Assert.Throws<IndexOutOfRangeException>(() => domain[-1]);
    }

    [Fact]
    public void RegisterInstance_IndexRequiresIdMatch()
    {
        // 经模块路径的键一致性约定（主数据侧直接写入不拦，模块侧拦——见模块测试）；
        // 这里验证内层索引对空 Id 的防御
        var data = new GameplayData();
        var errors = new List<string>();
        KorloLog.ErrorSink = m => errors.Add(m);
        try
        {
            data["7001"] = new FishData { Id = "" }; // 空实例 Id 拒入索引
            Assert.Single(errors);
            Assert.Empty(data.GetAll<FishData>());
        }
        finally
        {
            KorloLog.ErrorSink = m => Console.WriteLine(m);
        }
    }
}
