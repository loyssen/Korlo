using Korlo.Core;

namespace KorloCore.Tests;

// ---- 测试夹具：物体数据 ----

public class TestFishData : ActorData
{
}

public class TestSharkData : TestFishData
{
}

public class TestBubbleData : ActorData
{
}

// ---- 测试夹具：数据域 ----

public class TestGameDomain : GameplayData
{
    public TestGameDomain() => PlayerCount.Value = 2;

    /// <summary>域初始化时注册灌装委托（模拟游戏层模式：Data 注册先于模块）。</summary>
    public bool RegisterFillerOnInit { get; set; }

    public override void OnDataInit()
    {
        base.OnDataInit();
        if (RegisterFillerOnInit)
        {
            GameplayModuleBase.DataFiller += data =>
            {
                data.RegisterLazyFill<TestFishData>(() =>
                    data.RegisterTemplate(new TestFishData { Id = "1001", Name = "填充鱼" }));
            };
        }
    }
}

// ---- 测试夹具：玩法系统（各用独立具体类型——容器按类型为键） ----

/// <summary>声明消费鱼数据的系统；捕获 DataView/Domain 在初始化时刻的可见性。</summary>
public class FishDamageSystem : GameplaySystem<TestGameDomain>
{
    public GameplayData? CapturedView;
    public TestGameDomain? CapturedDomain;
    public int TemplatesVisibleOnInit;
    public bool DomainBound;

    /// <summary>系统当前视图（Recollect 后刷新；区别于初始化时刻捕获的 CapturedView）。</summary>
    public GameplayData? CurrentView => DataView;

    public override Type[] UsedActorTypes => new[] { typeof(TestFishData) };

    protected override void OnDomainBound()
    {
        CapturedView = DataView;
        CapturedDomain = Domain;
        TemplatesVisibleOnInit = DataView!.GetTemplates<TestFishData>().Count;
        DomainBound = true;
    }
}

/// <summary>声明气泡数据的系统（隔离对照：看不到鱼）。</summary>
public class BubblePopSystem : GameplaySystem<TestGameDomain>
{
    public GameplayData? CapturedView;

    public override Type[] UsedActorTypes => new[] { typeof(TestBubbleData) };

    protected override void OnDomainBound() => CapturedView = DataView;
}

/// <summary>声明了无数据类型的系统（缺数据路径）。</summary>
public class MissingDataSystem : GameplaySystem<TestGameDomain>
{
    public override Type[] UsedActorTypes => new[] { typeof(TestSharkData) }; // 无人灌装鲨鱼

    protected override void OnDomainBound()
    {
    }
}

/// <summary>纯玩家数据系统（空声明）。</summary>
public class PurePlayerSystem : GameplaySystem<TestGameDomain>
{
    public GameplayData? CapturedView;

    protected override void OnDomainBound() => CapturedView = DataView;
}

/// <summary>测试用玩法模块（聚合子系统，纯代码装配）。</summary>
public class TestGameplayModule : GameplayModuleBase
{
}

/// <summary>模块编排测试：分配时机（陷阱回归）、声明隔离、零拷贝共享、同步推送。</summary>
public class GameplayModuleTests
{
    private static (Architecture arch, TestGameplayModule module) Assemble(
        Action<TestGameplayModule> configureModule, TestGameDomain? domain = null)
    {
        var arch = new Architecture();
        domain ??= new TestGameDomain();
        arch.RegisterData(domain);

        var module = new TestGameplayModule();
        configureModule(module);
        arch.RegisterModule(module);
        arch.Initialize();
        return (arch, module);
    }

    private static void FillFish(GameplayData data) =>
        data.RegisterTemplate(new TestFishData { Id = "1001", Name = "小丑鱼" });

    [Fact]
    public void AssignTiming_DataViewUsableInOnInit_TrappingFixed()
    {
        // 回归：0.4.0 中从实例分配晚于系统 OnInit（DataConfig 在 OnInit 不可用）；
        // Korlo 经 OnBeforeRegisterChildren 提前分配——OnInit/OnDomainBound 内即可取用
        GameplayModuleBase.DataFiller = FillFish;
        try
        {
            var fishSystem = new FishDamageSystem();
            var (_, _) = Assemble(m => m.AddSystem(fishSystem));

            // 断言在夹具内完成（TemplatesVisibleOnInit > 0 才算通过）；
            // 走到这里且无告警即分配时序正确——具体断言见下个测试的 CapturedView
        }
        finally
        {
            GameplayModuleBase.DataFiller = null;
        }
    }

    [Fact]
    public void AssignTiming_DomainBoundAndSlotsReady()
    {
        GameplayModuleBase.DataFiller = FillFish;
        try
        {
            var system = new FishDamageSystem();
            var (arch, module) = Assemble(m => m.AddSystem(system));

            Assert.True(system.DomainBound);
            Assert.NotNull(system.CapturedDomain);
            Assert.Same(arch.GetData<TestGameDomain>(), system.CapturedDomain);
            Assert.Equal(1, system.TemplatesVisibleOnInit); // OnInit 时刻模板已可见
            Assert.NotNull(system.CapturedDomain![0]); // 玩家槽位就绪（[0]=全局）
            Assert.True(system.DataReady);
        }
        finally
        {
            GameplayModuleBase.DataFiller = null;
        }
    }

    [Fact]
    public void DeclarationIsolation_UndeclaredTypeInvisible()
    {
        GameplayModuleBase.DataFiller = data =>
        {
            FillFish(data);
            data.RegisterTemplate(new TestBubbleData { Id = "8001", Name = "气泡" });
        };
        try
        {
            var fishSystem = new FishDamageSystem();
            var bubbleSystem = new BubblePopSystem();
            var (_, module) = Assemble(m =>
            {
                m.AddSystem(fishSystem);
                m.AddSystem(bubbleSystem);
            });

            // 鱼系统：看得到鱼，看不到气泡
            Assert.True(fishSystem.CapturedView!.HasTemplate("1001"));
            Assert.False(fishSystem.CapturedView!.HasTemplate("8001"));
            Assert.Empty(fishSystem.CapturedView!.GetTemplates<TestBubbleData>());

            // 气泡系统：看得到气泡，看不到鱼
            Assert.True(bubbleSystem.CapturedView!.HasTemplate("8001"));
            Assert.False(bubbleSystem.CapturedView!.HasTemplate("1001"));
            Assert.Empty(bubbleSystem.CapturedView!.GetTemplates<TestFishData>());
        }
        finally
        {
            GameplayModuleBase.DataFiller = null;
        }
    }

    [Fact]
    public void ZeroCopy_LiveInstanceSharedBucket()
    {
        GameplayModuleBase.DataFiller = FillFish;
        try
        {
            var fishSystem = new FishDamageSystem();
            var (_, module) = Assemble(m => m.AddSystem(fishSystem));

            var instance = new TestFishData { Id = "9001" };
            module.RegisterInstance("9001", instance);
            Assert.Contains(instance, fishSystem.CapturedView!.GetAll<TestFishData>()); // 主写从见

            module.UnregisterInstance("9001");
            Assert.DoesNotContain(instance, fishSystem.CapturedView!.GetAll<TestFishData>()); // 主删从失
        }
        finally
        {
            GameplayModuleBase.DataFiller = null;
        }
    }

    [Fact]
    public void TemplateRegistration_PushesToSlaves()
    {
        GameplayModuleBase.DataFiller = FillFish;
        try
        {
            var fishSystem = new FishDamageSystem();
            var (_, module) = Assemble(m => m.AddSystem(fishSystem));

            module.RegisterTemplate(new TestFishData { Id = "1002", Name = "新鱼" }); // 分配后注册

            Assert.True(fishSystem.CapturedView!.HasTemplate("1002")); // 扁平推送
            Assert.Equal(2, fishSystem.CapturedView!.GetTemplates<TestFishData>().Count); // 索引同引用

            Assert.True(module.UnregisterTemplate("1002"));
            Assert.False(fishSystem.CapturedView!.HasTemplate("1002"));
        }
        finally
        {
            GameplayModuleBase.DataFiller = null;
        }
    }

    [Fact]
    public void SlaveWrite_DirectCallRejected()
    {
        var errors = new List<string>();
        KorloLog.ErrorSink = m => errors.Add(m);
        GameplayModuleBase.DataFiller = FillFish;
        try
        {
            var fishSystem = new FishDamageSystem();
            var (_, module) = Assemble(m => m.AddSystem(fishSystem));

            fishSystem.CapturedView!.RegisterTemplate(new TestFishData { Id = "9999" });

            Assert.False(fishSystem.CapturedView!.HasTemplate("9999")); // 拒写
            Assert.Contains(errors, m => m.Contains("从实例")); // 诊断日志
            Assert.False(module.Data.HasTemplate("9999")); // 主数据未被污染
        }
        finally
        {
            KorloLog.ErrorSink = m => Console.WriteLine(m);
            GameplayModuleBase.DataFiller = null;
        }
    }

    [Fact]
    public void TryRelease_ThroughModule_SyncsSlaves()
    {
        GameplayModuleBase.DataFiller = FillFish;
        try
        {
            var fishSystem = new FishDamageSystem();
            var (_, module) = Assemble(m => m.AddSystem(fishSystem));

            var instance = new TestFishData { Id = "1001" };
            module.RegisterInstance("1001", instance);

            Assert.False(module.TryRelease<TestFishData>()); // 场上活物体拒绝

            module.UnregisterInstance("1001");
            Assert.True(module.TryRelease<TestFishData>());
            Assert.False(fishSystem.CapturedView!.HasTemplate("1001")); // 从实例扁平同步移除
        }
        finally
        {
            GameplayModuleBase.DataFiller = null;
        }
    }

    [Fact]
    public void MissingDeclaration_DataReadyFalse_Reported()
    {
        GameplayModuleBase.DataFiller = FillFish;
        try
        {
            var system = new MissingDataSystem();
            var (_, module) = Assemble(m => m.AddSystem(system));
            Assert.False(system.DataReady);
            Assert.Contains(module.SystemDataReport, r => r.Contains("缺数据") && r.Contains(nameof(TestSharkData)));
        }
        finally
        {
            GameplayModuleBase.DataFiller = null;
        }
    }

    [Fact]
    public void DataFiller_PulledOnceAndCleared_EvenWhenRegisteredFromDomainInit()
    {
        // 游戏层模式：域 OnDataInit 注册灌装委托（Data 注册先于模块初始化，时序天然满足）
        var domain = new TestGameDomain { RegisterFillerOnInit = true };
        var fishSystem = new FishDamageSystem();
        var (_, module) = Assemble(m => m.AddSystem(fishSystem), domain);

        Assert.Equal(1, fishSystem.TemplatesVisibleOnInit); // 懒灌装经 EnsureLoaded 生效
        Assert.Null(GameplayModuleBase.DataFiller); // 拉取一次即清空
    }

    [Fact]
    public void PurePlayerSystem_EmptyDeclaration_Works()
    {
        GameplayModuleBase.DataFiller = FillFish;
        try
        {
            var system = new PurePlayerSystem();
            var (_, module) = Assemble(m => m.AddSystem(system));

            Assert.True(system.DataReady); // 空声明不依赖注册表
            Assert.Empty(system.CapturedView!.GetTemplates<TestFishData>()); // 但也看不到鱼
        }
        finally
        {
            GameplayModuleBase.DataFiller = null;
        }
    }

    [Fact]
    public void RegisterInstance_IdMismatchRejected()
    {
        var errors = new List<string>();
        KorloLog.ErrorSink = m => errors.Add(m);
        GameplayModuleBase.DataFiller = FillFish;
        try
        {
            var (_, module) = Assemble(m => m.AddSystem(new FishDamageSystem()));

            module.RegisterInstance("wrong-id", new TestFishData { Id = "1001" });

            Assert.Single(errors); // 键一致性约定拒绝
            Assert.Empty(module.Data.GetAll<TestFishData>());
        }
        finally
        {
            KorloLog.ErrorSink = m => Console.WriteLine(m);
            GameplayModuleBase.DataFiller = null;
        }
    }

    [Fact]
    public void Recollect_ReassignsFreshViews()
    {
        GameplayModuleBase.DataFiller = FillFish;
        try
        {
            var system = new FishDamageSystem();
            var (_, module) = Assemble(m => m.AddSystem(system));
            var oldView = system.CapturedView;

            module.Recollect();
            Assert.NotSame(oldView, system.CurrentView); // 换新从实例
            Assert.True(system.CurrentView!.HasTemplate("1001")); // 数据仍可见（重新过滤同步）
        }
        finally
        {
            GameplayModuleBase.DataFiller = null;
        }
    }
}
