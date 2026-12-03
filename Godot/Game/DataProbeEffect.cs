using Korlo.GodotGame;

namespace Korlo.Demo;

/// <summary>无头探针的具体泛型特效桩；验证 Godot 主程序集识别及数据初始化时序。</summary>
public partial class DataProbeEffect : EffectNode<FishData>
{
    public int SpawnHp;
    public bool ReturnAndThrow;
    public override void OnSpawn()
    {
        SpawnHp = Data.Hp;
        if (ReturnAndThrow)
        {
            ReturnAndThrow = false;
            Recycle();
            throw new InvalidOperationException("probe-return-then-throw");
        }
    }
}
