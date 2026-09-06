using Godot;
using Korlo.Core;
using Korlo.Godot;

namespace Korlo.Demo;

/// <summary>
/// 演示玩法系统：声明消费 DemoFishData（含子类 DemoSharkData 可见），
/// 验证整条链——场景装配 → 数据灌装 → 从实例分配 → 系统取数 → 逐帧驱动。
/// </summary>
public partial class DemoDamageSystemNode : GameplaySystemNode<DemoGameDomain>, IUpdate
{
    private int _frame;
    private int _instanceCount;

    public override Type[] UsedActorTypes => new[] { typeof(DemoFishData) };

    protected override void OnDomainBound()
    {
        // DataView 已就绪（分配先于注册——时序陷阱已消解）；Domain 已绑定
        var templates = DataView!.GetTemplates<DemoFishData>();
        var sharks = DataView.GetTemplates<DemoSharkData>();
        GD.Print($"[Demo] 伤害系统就绪：{templates.Count} 个鱼种模板（其中鲨鱼 {sharks.Count} 个，含子类口径），"
                 + $"玩家槽位：[0]全局={Domain![0] != null}，[1]玩家={Domain[1] != null}，DataReady={DataReady}");

        // 场上活实例（经模块唯一写入口注册——主数据 O(1)，从实例共享桶自动可见）
        var module = this.GetModule<DemoGameplayModuleNode>();
        for (var i = 0; i < 3; i++)
        {
            var fish = new DemoFishData { Id = $"910{i + 1}", Name = $"游动鱼{i + 1}", Hp = 30 };
            module.RegisterInstance(fish.Id, fish);
        }

        var shark = new DemoSharkData { Id = "9201", Name = "巡游鲨", Hp = 100, BiteDamage = 5 };
        module.RegisterInstance(shark.Id, shark);

        _instanceCount = 4;
        this.RegisterTick(); // 逐帧驱动（UpdateDispatcherNode）
    }

    public void OnUpdate(double delta)
    {
        _frame++;
        if (_frame % 30 != 0) return;

        var alive = DataView!.GetAll<DemoFishData>();
        GD.Print($"[Demo] 第 {_frame} 帧：场上活体 {alive.Count}/{_instanceCount}（GetAll 走共享索引桶，主侧增删自动可见）");

        // 第 60 帧回收一条实例，验证"主删从失"
        if (_frame == 60)
        {
            this.GetModule<DemoGameplayModuleNode>().UnregisterInstance("9101");
            _instanceCount--;
            GD.Print($"[Demo] 回收 9101：当前可见 {DataView.GetAll<DemoFishData>().Count}");
        }
    }
}
