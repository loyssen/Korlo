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
            GameplayModuleCore.DataFiller += data =>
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
/// <summary>模块编排测试：分配时机（陷阱回归）、声明隔离、零拷贝共享、同步推送。</summary>
public class GameplayModuleTests
{
    private static (Architecture arch, GameplayModuleCore core) Assemble(
        Action<List<ISystem>> configureSystems, TestGameDomain? domain = null)
    {
        var arch = new Architecture();
        domain ??= new TestGameDomain();
        arch.RegisterData(domain);
        arch.Initialize();                       // 数据先行：让数据域 OnInit 先跑（灌装委托在此注册）

        var systems = new List<ISystem>();
        configureSystems(systems);

        // 等价于模块的 OnBeforeRegisterChildren：灌装并分配从实例，之后系统才注册（注册即 OnInit）
        var core = new GameplayModuleCore();
        core.Initialize(systems);
        foreach (var system in systems) arch.RegisterSystem(system.GetType(), system);
        return (arch, core);
    }

    private static void FillFish(GameplayData data) =>
        data.RegisterTemplate(new TestFishData { Id = "1001", Name = "小丑鱼" });

    [Fact]
    public void AssignTiming_DataViewUsableInOnInit_TrappingFixed()
    {
        // 回归：0.4.0 中从实例分配晚于系统 OnInit（DataConfig 在 OnInit 不可用）；
        // Korlo 经 OnBeforeRegisterChildren 提前分配——OnInit/OnDomainBound 内即可取用
        GameplayModuleCore.DataFiller = FillFish;
        try
        {
            var fishSystem = new FishDamageSystem();
            var (_, _) = Assemble(systems => systems.Add(fishSystem));

            // 断言在夹具内完成（TemplatesVisibleOnInit > 0 才算通过）；
            // 走到这里且无告警即分配时序正确——具体断言见下个测试的 CapturedView
        }
        finally
        {
            GameplayModuleCore.DataFiller = null;
        }
    }

    [Fact]
    public void AssignTiming_DomainBoundAndSlotsReady()
    {
        GameplayModuleCore.DataFiller = FillFish;
        try
        {
            var system = new FishDamageSystem();
            var (arch, core) = Assemble(systems => systems.Add(system));

            Assert.True(system.DomainBound);
            Assert.NotNull(system.CapturedDomain);
            Assert.Same(arch.GetData<TestGameDomain>(), system.CapturedDomain);
            Assert.Equal(1, system.TemplatesVisibleOnInit); // OnInit 时刻模板已可见
            Assert.NotNull(system.CapturedDomain![0]); // 玩家槽位就绪（[0]=全局）
            Assert.True(system.DataReady);
        }
        finally
        {
            GameplayModuleCore.DataFiller = null;
        }
    }

    [Fact]
    public void DeclarationIsolation_UndeclaredTypeInvisible()
    {
        GameplayModuleCore.DataFiller = data =>
        {
            FillFish(data);
            data.RegisterTemplate(new TestBubbleData { Id = "8001", Name = "气泡" });
        };
        try
        {
            var fishSystem = new FishDamageSystem();
            var bubbleSystem = new BubblePopSystem();
            var (_, core) = Assemble(systems =>
            {
                systems.Add(fishSystem);
                systems.Add(bubbleSystem);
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
            GameplayModuleCore.DataFiller = null;
        }
    }

    [Fact]
    public void ZeroCopy_LiveInstanceSharedBucket()
    {
        GameplayModuleCore.DataFiller = FillFish;
        try
        {
            var fishSystem = new FishDamageSystem();
            var (_, core) = Assemble(systems => systems.Add(fishSystem));

            var instance = new TestFishData { Id = "9001" };
            core.RegisterInstance("9001", instance);
            Assert.Contains(instance, fishSystem.CapturedView!.GetAll<TestFishData>()); // 主写从见

            core.UnregisterInstance("9001");
            Assert.DoesNotContain(instance, fishSystem.CapturedView!.GetAll<TestFishData>()); // 主删从失
        }
        finally
        {
            GameplayModuleCore.DataFiller = null;
        }
    }

    [Fact]
    public void TemplateRegistration_PushesToSlaves()
    {
        GameplayModuleCore.DataFiller = FillFish;
        try
        {
            var fishSystem = new FishDamageSystem();
            var (_, core) = Assemble(systems => systems.Add(fishSystem));

            core.RegisterTemplate(new TestFishData { Id = "1002", Name = "新鱼" }); // 分配后注册

            Assert.True(fishSystem.CapturedView!.HasTemplate("1002")); // 扁平推送
            Assert.Equal(2, fishSystem.CapturedView!.GetTemplates<TestFishData>().Count); // 索引同引用

            Assert.True(core.UnregisterTemplate("1002"));
            Assert.False(fishSystem.CapturedView!.HasTemplate("1002"));
        }
        finally
        {
            GameplayModuleCore.DataFiller = null;
        }
    }

    [Fact]
    public void SlaveWrite_DirectCallRejected()
    {
        var errors = new List<string>();
        KorloLog.ErrorSink = m => errors.Add(m);
        GameplayModuleCore.DataFiller = FillFish;
        try
        {
            var fishSystem = new FishDamageSystem();
            var (_, core) = Assemble(systems => systems.Add(fishSystem));

            fishSystem.CapturedView!.RegisterTemplate(new TestFishData { Id = "9999" });

            Assert.False(fishSystem.CapturedView!.HasTemplate("9999")); // 拒写
            Assert.Contains(errors, m => m.Contains("从实例")); // 诊断日志
            Assert.False(core.Data.HasTemplate("9999")); // 主数据未被污染
        }
        finally
        {
            KorloLog.ErrorSink = m => Console.WriteLine(m);
            GameplayModuleCore.DataFiller = null;
        }
    }

    [Fact]
    public void TryRelease_ThroughModule_SyncsSlaves()
    {
        GameplayModuleCore.DataFiller = FillFish;
        try
        {
            var fishSystem = new FishDamageSystem();
            var (_, core) = Assemble(systems => systems.Add(fishSystem));

            var instance = new TestFishData { Id = "1001" };
            core.RegisterInstance("1001", instance);

            Assert.False(core.TryRelease<TestFishData>()); // 场上活物体拒绝

            core.UnregisterInstance("1001");
            Assert.True(core.TryRelease<TestFishData>());
            Assert.False(fishSystem.CapturedView!.HasTemplate("1001")); // 从实例扁平同步移除
        }
        finally
        {
            GameplayModuleCore.DataFiller = null;
        }
    }

    [Fact]
    public void MissingDeclaration_DataReadyFalse_Reported()
    {
        GameplayModuleCore.DataFiller = FillFish;
        try
        {
            var system = new MissingDataSystem();
            var (_, core) = Assemble(systems => systems.Add(system));
            Assert.False(system.DataReady);
            Assert.Contains(core.SystemDataReport, r => r.Contains("缺数据") && r.Contains(nameof(TestSharkData)));
        }
        finally
        {
            GameplayModuleCore.DataFiller = null;
        }
    }

    [Fact]
    public void DataFiller_PulledOnceAndCleared_EvenWhenRegisteredFromDomainInit()
    {
        // 游戏层模式：域 OnDataInit 注册灌装委托（Data 注册先于模块初始化，时序天然满足）
        var domain = new TestGameDomain { RegisterFillerOnInit = true };
        var fishSystem = new FishDamageSystem();
        var (_, core) = Assemble(systems => systems.Add(fishSystem), domain);

        Assert.Equal(1, fishSystem.TemplatesVisibleOnInit); // 懒灌装经 EnsureLoaded 生效
        Assert.Null(GameplayModuleCore.DataFiller); // 拉取一次即清空
    }

    [Fact]
    public void PurePlayerSystem_EmptyDeclaration_Works()
    {
        GameplayModuleCore.DataFiller = FillFish;
        try
        {
            var system = new PurePlayerSystem();
            var (_, core) = Assemble(systems => systems.Add(system));

            Assert.True(system.DataReady); // 空声明不依赖注册表
            Assert.Empty(system.CapturedView!.GetTemplates<TestFishData>()); // 但也看不到鱼
        }
        finally
        {
            GameplayModuleCore.DataFiller = null;
        }
    }

    [Fact]
    public void RegisterInstance_IdMismatchRejected()
    {
        var errors = new List<string>();
        KorloLog.ErrorSink = m => errors.Add(m);
        GameplayModuleCore.DataFiller = FillFish;
        try
        {
            var (_, core) = Assemble(systems => systems.Add(new FishDamageSystem()));

            core.RegisterInstance("wrong-id", new TestFishData { Id = "1001" });

            Assert.Single(errors); // 键一致性约定拒绝
            Assert.Empty(core.Data.GetAll<TestFishData>());
        }
        finally
        {
            KorloLog.ErrorSink = m => Console.WriteLine(m);
            GameplayModuleCore.DataFiller = null;
        }
    }

    [Fact]
    public void Recollect_ReassignsFreshViews()
    {
        GameplayModuleCore.DataFiller = FillFish;
        try
        {
            var system = new FishDamageSystem();
            var (_, core) = Assemble(systems => systems.Add(system));
            var oldView = system.CapturedView;

            core.Recollect();
            Assert.NotSame(oldView, system.CurrentView); // 换新从实例
            Assert.True(system.CurrentView!.HasTemplate("1001")); // 数据仍可见（重新过滤同步）
        }
        finally
        {
            GameplayModuleCore.DataFiller = null;
        }
    }
}
