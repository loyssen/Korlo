using Godot;
using Korlo.GodotGame;
using Korlo.Core;

namespace Korlo.Demo;

/// <summary>无头实体契约探针；通过 --actor-contract-probe 显式运行。</summary>
internal static class ActorContractProbe
{
    public static void Run(PawnModuleNode pool)
    {
        var architecture = Architecture.Interface!;
        var parameters = architecture.GetUtility<GameParams>();
        var domain = architecture.GetData<DemoGameDomain>();
        Require(parameters.IsLoaded, "Utility 已装载");
        Require(domain.InitialBulletDamage == parameters.Get<int>("炮弹-伤害")
            && domain.InitialSceneWidth == parameters.Get<float>("场景-宽度")
            && domain.InitialSceneLength == parameters.Get<float>("场景-长度"), "数据初始化消费参数");
        GD.Print("[GameParams] PASS：Utility 反射注册、启动装载、数据初始化取值");
        var template = new FishData { Id = "probe-template", Hp = 30 };
        pool.RegisterFactory("actor-probe", () =>
        {
            var actor = new DataProbeEffect();
            actor.BindData(template, new FishData { Id = "probe-instance" },
                static (source, target) => source.CopyInstance(target));
            return actor;
        });
        var first = pool.Spawn<DataProbeEffect>("actor-probe")!;
        Require(first is IController && first.GetArchitecture() == Architecture.Interface, "Controller 接线");
        Require(first.SpawnHp == 30, "OnSpawn 前恢复数据");
        var old = first.PlaybackVersion;
        pool.Despawn(first);
        Require(!first.TryFeedback(old, 0), "提前回收不反馈");
        var second = pool.Spawn<DataProbeEffect>("actor-probe")!;
        Require(ReferenceEquals(first, second), "池对象复用");
        Require(!second.TryFeedback(old, 0), "旧回调失效");
        if (second.TryFeedback(second.PlaybackVersion, 0)) second.Data.Hp -= 5;
        Require(second.Data.Hp == 25 && template.Hp == 30, "实例与模板分离");
        Require(!second.TryFeedback(second.PlaybackVersion, 0), "反馈只触发一次");
        pool.Despawn(second);
        var third = pool.Spawn<DataProbeEffect>("actor-probe")!;
        Require(third.Data.Hp == 30 && third.Data.Id == "probe-instance", "复原保留身份");
        pool.RemoveChild(third);
        pool.AddChild(third);
        pool.Despawn(third);
        Require(!third.Visible && third.ProcessMode == Node.ProcessModeEnum.Disabled, "离树后仍正确归还");
        third.ReturnAndThrow = true;
        try
        {
            pool.Spawn<DataProbeEffect>("actor-probe");
            throw new InvalidOperationException("探针预期 OnSpawn 抛异常");
        }
        catch (InvalidOperationException error) when (error.Message == "probe-return-then-throw") { }
        var fourth = pool.Spawn<DataProbeEffect>("actor-probe")!;
        var fifth = pool.Spawn<DataProbeEffect>("actor-probe")!;
        Require(!ReferenceEquals(fourth, fifth) && fourth.Lifetime.IsActive, "异常回滚不能重复入池");
        pool.Despawn(fourth);
        pool.Despawn(fifth);
        GD.Print("[ActorContract] PASS：Controller、泛型绑定、出场复原、提前回收、旧回调失效");
    }

    private static void Require(bool passed, string contract)
    {
        if (!passed) throw new InvalidOperationException("实体契约失败：" + contract);
    }
}
