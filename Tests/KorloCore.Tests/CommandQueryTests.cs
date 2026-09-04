using Korlo.Core;

namespace KorloCore.Tests;

public class CounterData : AbstractData
{
    public BindableProperty<int> Count = new();

    protected override void OnInit() { }
}

public struct CountedEvent
{
    public int Value;
}

public class AddCountCommand : AbstractCommand
{
    protected override void OnExecute() => this.GetData<CounterData>().Count.Value++;
}

public class AddCountReturnCommand : AbstractCommand<int>
{
    protected override int OnExecute()
    {
        var data = this.GetData<CounterData>();
        data.Count.Value++;
        this.SendEvent(new CountedEvent { Value = data.Count.Value });
        return data.Count.Value;
    }
}

public class GetCountQuery : AbstractQuery<int>
{
    protected override int OnDo() => this.GetData<CounterData>().Count.Value;
}

/// <summary>模拟表现层消费者：实现纯 C# IController 验证能力接口人体工学。</summary>
public class TestController : IController
{
    private readonly IArchitecture _architecture;

    public TestController(IArchitecture architecture) => _architecture = architecture;

    public IArchitecture GetArchitecture() => _architecture;
}

public class CommandQueryTests
{
    private static Architecture NewArchWithData()
    {
        var arch = new Architecture();
        arch.RegisterData(new CounterData());
        arch.Initialize();
        return arch;
    }

    [Fact]
    public void Command_MutatesData()
    {
        var arch = NewArchWithData();

        arch.SendCommand(new AddCountCommand());
        arch.SendCommand(new AddCountCommand());

        Assert.Equal(2, arch.GetData<CounterData>().Count.Value);
    }

    [Fact]
    public void Command_WithResult_ReturnsValue()
    {
        var arch = NewArchWithData();

        var result = arch.SendCommand(new AddCountReturnCommand());

        Assert.Equal(1, result);
    }

    [Fact]
    public void Command_CanSendEvent_ReachesListeners()
    {
        var arch = NewArchWithData();
        CountedEvent? received = null;
        arch.RegisterEvent<CountedEvent>(e => received = e);

        arch.SendCommand(new AddCountReturnCommand());

        Assert.NotNull(received);
        Assert.Equal(1, received!.Value.Value);
    }

    [Fact]
    public void Query_ReadsData()
    {
        var arch = NewArchWithData();
        arch.SendCommand(new AddCountCommand());

        Assert.Equal(1, arch.SendQuery(new GetCountQuery()));
    }

    [Fact]
    public void Controller_ExtensionErgonomics_Work()
    {
        var arch = NewArchWithData();
        var controller = new TestController(arch);
        var received = 0;
        controller.RegisterEvent<CountedEvent>(e => received = e.Value);

        controller.SendCommand<AddCountCommand>();
        controller.SendCommand(new AddCountReturnCommand());
        var count = controller.SendQuery(new GetCountQuery());
        var data = controller.GetData<CounterData>();

        Assert.Equal(2, count);
        Assert.Equal(2, data.Count.Value);
        Assert.Equal(2, received);
    }

    [Fact]
    public void UnregisteredCommand_GetArchitecture_Throws()
    {
        var command = new AddCountCommand();
        Assert.Throws<InvalidOperationException>(() =>
            ((IBelongToArchitecture)command).GetArchitecture());
    }
}
