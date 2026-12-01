using Korlo.Core;

namespace KorloCore.Tests;

/// <summary>
/// 初始化/反初始化编排顺序断言：
/// Data → 直注册 System → Module（子级系统在模块 OnInit 前逐个初始化）；
/// Deinit 按 Module → System（逆序）→ Data（逆序）。
/// 注：架构容器以类型为键，每个具体 System/Data/Module 类型仅一个实例——夹具因此各用独立类。
/// </summary>
public class LifecycleOrderTests
{
    private abstract class RecordingBase
    {
        protected readonly string Name;
        protected readonly List<string> Log;

        protected RecordingBase(string name, List<string> log)
        {
            Name = name;
            Log = log;
        }
    }

    private abstract class RecordingData : AbstractData
    {
        protected readonly string Name;
        protected readonly List<string> Log;

        protected RecordingData(string name, List<string> log)
        {
            Name = name;
            Log = log;
        }

        protected override void OnInit() => Log.Add($"{Name}:init");
        protected override void OnDeinit() => Log.Add($"{Name}:deinit");
    }

    private abstract class RecordingSystem : AbstractSystem
    {
        protected readonly string Name;
        protected readonly List<string> Log;

        protected RecordingSystem(string name, List<string> log)
        {
            Name = name;
            Log = log;
        }

        protected override void OnInit() => Log.Add($"{Name}:init");
        protected override void OnDeinit() => Log.Add($"{Name}:deinit");
    }

    private abstract class RecordingModule : ModuleBase
    {
        protected readonly string Name;
        protected readonly List<string> Log;

        protected RecordingModule(string name, List<string> log)
        {
            Name = name;
            Log = log;
        }

        protected override void OnInit() => Log.Add($"{Name}:init");
        protected override void OnDeinit() => Log.Add($"{Name}:deinit");
    }

    // ---- 每个测试场景独立的具体类型（容器按类型为键） ----

    private class LogData : RecordingData
    {
        public LogData(string name, List<string> log) : base(name, log) { }
    }

    private class DirectSystem : RecordingSystem
    {
        public DirectSystem(string name, List<string> log) : base(name, log) { }
    }

    private class ChildSystem : RecordingSystem
    {
        public ChildSystem(string name, List<string> log) : base(name, log) { }
    }

    private class SingleModule : RecordingModule
    {
        public SingleModule(string name, List<string> log) : base(name, log) { }
    }

    private class SystemOfA : RecordingSystem
    {
        public SystemOfA(string name, List<string> log) : base(name, log) { }
    }

    private class ModuleA : RecordingModule
    {
        public ModuleA(string name, List<string> log) : base(name, log) { }
    }

    private class ModuleB : RecordingModule
    {
        public ModuleB(string name, List<string> log) : base(name, log) { }
    }

    [Fact]
    public void Initialize_OrderIsData_System_ModuleChildren_Module()
    {
        var log = new List<string>();
        var arch = new Architecture();

        var module = new SingleModule("Module", log);
        module.AddSystem(new ChildSystem("ChildSystem", log));

        arch.RegisterModule(module);
        arch.RegisterSystem(new DirectSystem("DirectSystem", log));
        arch.RegisterData(new LogData("Data", log));

        arch.Initialize();

        Assert.Equal(
            new[] { "Data:init", "DirectSystem:init", "ChildSystem:init", "Module:init" },
            log);
    }

    [Fact]
    public void Initialize_ModuleOrderFollowsRegistrationOrder()
    {
        var log = new List<string>();
        var arch = new Architecture();

        var moduleA = new ModuleA("ModuleA", log);
        moduleA.AddSystem(new SystemOfA("SystemOfA", log));
        var moduleB = new ModuleB("ModuleB", log);

        arch.RegisterModule(moduleA);
        arch.RegisterModule(moduleB);
        arch.Initialize();

        Assert.Equal(
            new[] { "SystemOfA:init", "ModuleA:init", "ModuleB:init" },
            log);
    }

    [Fact]
    public void Register_AfterInitialize_InitsImmediately()
    {
        var log = new List<string>();
        var arch = new Architecture();
        arch.Initialize();

        arch.RegisterData(new LogData("LateData", log));

        Assert.Equal(new[] { "LateData:init" }, log);
        Assert.True(arch.GetData<LogData>().Initialized);
    }

    [Fact]
    public void Initialize_Twice_IsIdempotent()
    {
        var log = new List<string>();
        var arch = new Architecture();
        arch.RegisterData(new LogData("Data", log));

        arch.Initialize();
        arch.Initialize();

        Assert.Single(log);
    }

    [Fact]
    public void Deinit_ReverseOrder_ModuleFirst_DataLast()
    {
        var log = new List<string>();
        var arch = new Architecture();

        var module = new SingleModule("Module", log);
        module.AddSystem(new ChildSystem("ChildSystem", log));

        arch.RegisterModule(module);
        arch.RegisterSystem(new DirectSystem("DirectSystem", log));
        arch.RegisterData(new LogData("Data", log));
        arch.Initialize();
        log.Clear();

        arch.Deinit();

        Assert.Equal(
            new[] { "Module:deinit", "ChildSystem:deinit", "DirectSystem:deinit", "Data:deinit" },
            log);
    }

    [Fact]
    public void Deinit_ClearsEverything_AllowsFreshAssembly()
    {
        var log = new List<string>();
        var arch = new Architecture();
        arch.RegisterData(new LogData("Data", log));
        arch.Initialize();

        arch.Deinit();

        Assert.False(arch.Initialized);
        Assert.Throws<InvalidOperationException>(() => arch.GetData<LogData>());

        // 重新装配可行（玩法切换/测试复用场景）
        arch.RegisterData(new LogData("Data2", log));
        arch.Initialize();
        Assert.Equal(new[] { "Data:init", "Data:deinit", "Data2:init" }, log);
    }
}
