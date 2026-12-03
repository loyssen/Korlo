using Korlo.Core;

namespace KorloCore.Tests;

public class GameParamsTests
{
    private const string Valid = """
        [{"Name":"伤害","Type":"int","Value":10},
         {"Name":"宽度","Type":"float","Value":9},
         {"Name":"比例","Type":"double","Value":1.5},
         {"Name":"启用","Type":"bool","Value":true},
         {"Name":"标题","Type":"string","Value":"示例"}]
        """;

    [Fact]
    public void ExactTypesAndLoadOnce()
    {
        var p = new GameParams();
        Assert.Throws<InvalidOperationException>(() => p.Get<int>("伤害"));
        p.LoadJson(Valid);
        Assert.Equal(10, p.Get<int>("伤害"));
        Assert.Equal(9f, p.Get<float>("宽度"));
        Assert.Equal(1.5d, p.Get<double>("比例"));
        Assert.True(p.Get<bool>("启用"));
        Assert.Equal("示例", p.Get<string>("标题"));
        Assert.Throws<InvalidOperationException>(() => p.Get<float>("伤害"));
        Assert.Throws<InvalidOperationException>(() => p.Get<object>("伤害"));
        Assert.Throws<KeyNotFoundException>(() => p.Get<int>("不存在"));
        Assert.Throws<InvalidOperationException>(() => p.LoadJson(Valid));
    }

    [Theory]
    [InlineData("[{\"Name\":\"x\",\"Type\":\"int\",\"Value\":2147483648}]")]
    [InlineData("[{\"Name\":\"x\",\"Type\":\"float\",\"Value\":1e100}]")]
    [InlineData("[{\"Name\":\"x\",\"Type\":\"double\",\"Value\":1e400}]")]
    [InlineData("[{\"Name\":\"x\",\"Type\":\"bool\",\"Value\":\"true\"}]")]
    [InlineData("[{\"Name\":\"x\",\"Type\":\"string\",\"Value\":null}]")]
    [InlineData("[{\"Name\":\"x\",\"Type\":\"other\",\"Value\":1}]")]
    [InlineData("[{\"Name\":\" \",\"Type\":\"int\",\"Value\":1}]")]
    [InlineData("[{\"Name\":\" x\",\"Type\":\"int\",\"Value\":1}]")]
    [InlineData("[{\"Name\":\"x \",\"Type\":\"int\",\"Value\":1}]")]
    [InlineData("[{}]")]
    [InlineData("[null]")]
    [InlineData("{}")]
    [InlineData("[{\"Name\":\"x\",\"Type\":\"int\",\"Value\":1},{\"Name\":\"x\",\"Type\":\"int\",\"Value\":2}]")]
    public void InvalidInputDoesNotPublishPartialSnapshot(string json)
    {
        var p = new GameParams();
        Assert.Throws<FormatException>(() => p.LoadJson(json));
        Assert.False(p.IsLoaded);
        p.LoadJson(Valid);
        Assert.Equal(10, p.Get<int>("伤害"));
    }

    public sealed class Utility : IUtility { }
    public abstract class AbstractUtility : IUtility { }
    public sealed class ArgsUtility : IUtility { public ArgsUtility(int value) { } }
    public sealed class BrokenUtility : IUtility { public BrokenUtility() => throw new Exception("constructor"); }
    private sealed class InitialData : AbstractData
    {
        public int Damage;
        protected override void OnInit() => Damage = this.GetUtility<GameParams>().Get<int>("伤害");
    }

    [Fact]
    public void ParametersAreAvailableDuringDataInitializationAndCopied()
    {
        var arch = new Architecture();
        arch.RegisterUtilities(typeof(Utility), typeof(GameParams));
        arch.GetUtility<GameParams>().LoadJson(Valid);
        var data = arch.RegisterData(new InitialData());
        arch.Initialize();
        Assert.Equal(10, data.Damage);
        data.Damage--;
        Assert.Equal(10, arch.GetUtility<GameParams>().Get<int>("伤害"));
        Assert.Throws<InvalidOperationException>(() => arch.RegisterUtilities(typeof(Utility)));
        arch.Deinit();
        arch.RegisterUtilities(typeof(GameParams));
        Assert.False(arch.GetUtility<GameParams>().IsLoaded);
    }

    [Theory]
    [InlineData(typeof(string))]
    [InlineData(typeof(IUtility))]
    [InlineData(typeof(AbstractUtility))]
    [InlineData(typeof(ArgsUtility))]
    [InlineData(typeof(List<>))]
    public void InvalidListDoesNotRegisterEarlierEntries(Type invalid)
    {
        var arch = new Architecture();
        Assert.Throws<ArgumentException>(() => arch.RegisterUtilities(typeof(Utility), invalid));
        Assert.Throws<InvalidOperationException>(() => arch.GetUtility<Utility>());
    }

    [Fact]
    public void DuplicateAndFailingConstructorsDoNotPublishNewUtilities()
    {
        var arch = new Architecture();
        Assert.Throws<ArgumentException>(() => arch.RegisterUtilities(typeof(Utility), typeof(Utility)));
        Assert.Throws<InvalidOperationException>(() => arch.GetUtility<Utility>());
        Assert.Throws<InvalidOperationException>(() => arch.RegisterUtilities(typeof(Utility), typeof(BrokenUtility)));
        Assert.Throws<InvalidOperationException>(() => arch.GetUtility<Utility>());
        arch.RegisterUtilities(typeof(Utility));
        Assert.Throws<ArgumentException>(() => arch.RegisterUtilities(typeof(GameParams), typeof(Utility)));
        Assert.Throws<InvalidOperationException>(() => arch.GetUtility<GameParams>());
    }
}
