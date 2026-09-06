using Korlo.Core;

namespace Korlo.Demo;

/// <summary>
/// 演示玩法数据域（GameplayData 子类，注册为 IData）。
/// 灌装走数据管线：OnDataInit 注册 DataFiller，为各物体数据类型挂懒灌装器——
/// 系统声明消费的类型首次 EnsureLoaded 时才读 json（未声明的类型永不加载）。
/// </summary>
public class DemoGameDomain : GameplayData
{
    public DemoGameDomain() => PlayerCount.Value = 1;

    /// <summary>投币数（流程条件消费：演示数据驱动转换）。</summary>
    public BindableProperty<int> Coins = new(0);

    /// <summary>分数（击杀计分；HUD 订阅显示）。</summary>
    public BindableProperty<int> Score = new(0);

    public override void OnDataInit()
    {
        base.OnDataInit();

        GameplayModuleBase.DataFiller += data =>
        {
            // 懒灌装：按系统声明按需加载（EnsureLoaded 驱动）
            data.RegisterLazyFill<FishData>(() =>
                data.InitData(JsonTemplateLoader.Load<FishData>("res://GameData/FishData.json")));
            data.RegisterLazyFill<FormationData>(() =>
                data.InitData(JsonTemplateLoader.Load<FormationData>("res://GameData/FormationData.json")));
            // 注：PathConfig 为无基类普通类（路径系统数据），随 Flow 模块接入时另行装载
        };
    }
}
