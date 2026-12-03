using Godot;
using Korlo.Core;
using Korlo.GodotGame;

namespace Korlo.Demo;

/// <summary>
/// 演示玩法系统：声明消费管线生成的 FishData，验证数据管线闭环——
/// 场景装配 → 懒灌装（EnsureLoaded 首次读 json）→ 从实例分配 → 系统取数 → 逐帧驱动。
/// </summary>
public partial class DamageSystem : GameplaySystemNode<DemoGameDomain>, IUpdate
{
    private int _frame;
    private int _instanceCount;

    public override Type[] UsedActorTypes => new[] { typeof(FishData) };

    protected override void OnDomainBound()
    {
        // DataView 已就绪（分配先于注册）；FishData 来自数据管线（懒灌装已触发）
        var templates = DataView!.GetTemplates<FishData>();
        var withHp = templates.Count(t => t.Hp > 0);
        GD.Print($"[Demo] 伤害系统就绪：{templates.Count} 个鱼种模板（管线懒灌装，其中 Hp>0 共 {withHp}），"
                 + $"玩家槽位：[0]全局={Domain![0] != null}，DataReady={DataReady}");

        // 场上活实例（经模块唯一写入口注册——主数据 O(1)，从实例共享桶自动可见）
        var module = this.GetModule<GameplayModule>();
        for (var i = 0; i < 3; i++)
            module.RegisterInstance($"910{i + 1}", new FishData { Id = $"910{i + 1}", Name = $"游动鱼{i + 1}", Hp = 30 });

        _instanceCount = 3;
        this.RegisterTick(); // 逐帧驱动（UpdateDispatcher）
    }

    public void OnUpdate(double delta)
    {
        _frame++;
        if (_frame % 30 != 0) return;

        var alive = DataView!.GetAll<FishData>();
        GD.Print($"[Demo] 第 {_frame} 帧：场上活体 {alive.Count}/{_instanceCount}（GetAll 走共享索引桶，主侧增删自动可见）");

        // 第 60 帧回收一条实例，验证"主删从失"
        if (_frame == 60)
        {
            this.GetModule<GameplayModule>().UnregisterInstance("9101");
            _instanceCount--;
            GD.Print($"[Demo] 回收 9101：当前可见 {DataView.GetAll<FishData>().Count}");
        }
    }
}
