using Korlo.Core;

namespace Korlo.Demo;

/// <summary>演示鱼种数据（ActorData 子类——数据管线的生成类将来就是这种形态）。</summary>
public class DemoFishData : ActorData
{
    /// <summary>血量。</summary>
    public float Hp;
}

/// <summary>鲨鱼（DemoFishData 子类——验证"声明基类时子类数据可见"的含子类口径）。</summary>
public class DemoSharkData : DemoFishData
{
    /// <summary>撕咬伤害。</summary>
    public float BiteDamage;
}
