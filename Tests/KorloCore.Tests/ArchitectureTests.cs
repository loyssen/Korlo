using Korlo.Core;

namespace KorloCore.Tests;

public class ArchitectureTests
{
    private class SampleData : AbstractData
    {
        protected override void OnInit() { }
    }

    private class SampleSystem : AbstractSystem
    {
        protected override void OnInit() { }
    }

    private class SampleModule : ModuleBase
    {
        protected override void OnInit() { }
    }

    private class SampleUtility : IUtility
    {
    }

    [Fact]
    public void RegisterAndGet_Roundtrip_AllLayers()
    {
        var arch = new Architecture();
        var data = new SampleData();
        var system = new SampleSystem();
        var module = new SampleModule();
        var utility = new SampleUtility();

        arch.RegisterData(data);
        arch.RegisterSystem(system);
        arch.RegisterModule(module);
        arch.RegisterUtility(utility);

        Assert.Same(data, arch.GetData<SampleData>());
        Assert.Same(system, arch.GetSystem<SampleSystem>());
        Assert.Same(module, arch.GetModule<SampleModule>());
        Assert.Same(utility, arch.GetUtility<SampleUtility>());
    }

    [Fact]
    public void Register_Duplicate_ThrowsWithTypeName()
    {
        var arch = new Architecture();
        arch.RegisterData(new SampleData());

        var ex = Assert.Throws<InvalidOperationException>(() => arch.RegisterData(new SampleData()));
        Assert.Contains(nameof(SampleData), ex.Message);
    }

    [Fact]
    public void Get_Unregistered_ThrowsWithHint()
    {
        var arch = new Architecture();

        var ex = Assert.Throws<InvalidOperationException>(() => arch.GetData<SampleData>());
        Assert.Contains("未注册", ex.Message);
    }

    [Fact]
    public void Register_ByType_KeyedByDeclaredType()
    {
        var arch = new Architecture();
        var system = new SampleSystem();

        arch.RegisterSystem(typeof(SampleSystem), system);

        Assert.Same(system, arch.GetSystem<SampleSystem>());
        Assert.Same(system, arch.GetByType(typeof(SampleSystem)));
    }

    [Fact]
    public void Register_TypeMismatch_Throws()
    {
        var arch = new Architecture();

        Assert.Throws<InvalidOperationException>(() => arch.RegisterSystem(typeof(SampleData), new SampleSystem()));
    }

    [Fact]
    public void Current_SetAndClearedByDeinit()
    {
        var arch = new Architecture();
        Architecture.Current = arch;
        Assert.Same(arch, Architecture.Current);

        arch.Deinit();
        Assert.Null(Architecture.Current);
    }

    [Fact]
    public void Deinit_DoesNotClearForeignCurrent()
    {
        var archA = new Architecture();
        var archB = new Architecture();
        Architecture.Current = archB;

        archA.Deinit();
        Assert.Same(archB, Architecture.Current);
    }

    [Fact]
    public void TwoArchitectures_AreIsolated()
    {
        var archA = new Architecture();
        var archB = new Architecture();
        var data = new SampleData();

        archA.RegisterData(data);

        Assert.Same(data, archA.GetData<SampleData>());
        Assert.Throws<InvalidOperationException>(() => archB.GetData<SampleData>());
    }
}
