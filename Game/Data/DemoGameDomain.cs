using Korlo.Core;

namespace Korlo.Demo;

/// <summary>
/// 演示玩法数据域（GameplayData 子类，注册为 IData）。
/// 游戏层灌装的标准姿势：OnDataInit 里注册 DataFiller（Data 注册先于玩法模块，时序天然满足），
/// 模块初始化时拉取一次即清空——框架层经此反转依赖，不认识游戏数据源。
/// </summary>
public class DemoGameDomain : GameplayData
{
    public DemoGameDomain() => PlayerCount.Value = 1;

    public override void OnDataInit()
    {
        base.OnDataInit();

        GameplayModuleBase.DataFiller += data =>
        {
            data.RegisterTemplate(new DemoFishData { Id = "1001", Name = "小丑鱼", Hp = 10 });
            data.RegisterTemplate(new DemoFishData { Id = "1002", Name = "河豚", Hp = 20 });
            data.RegisterTemplate(new DemoSharkData { Id = "2001", Name = "大白鲨", Hp = 100, BiteDamage = 5 });
        };
    }
}
