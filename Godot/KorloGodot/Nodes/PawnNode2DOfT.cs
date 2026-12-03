using Korlo.Core;

namespace Korlo.GodotGame;

/// <summary>绑定 ActorData 派生数据的实体形态；配置固定，实例就地复原。</summary>
public partial class PawnNode2D<T> : PawnNode2D where T : ActorData
{
    private readonly ActorBinding<T> _binding = new();
    /// <summary>本实体的运行实例；与系统注册使用同一对象。</summary>
    public T Data => _binding.Data;
    /// <summary>固定模板（只读约定）。</summary>
    public T Template => _binding.Template;

    /// <summary>工厂构造或回池后绑定；复原函数可调用生成类 CopyInstance。</summary>
    public void BindData(T template, T data, Action<T, T> restore)
    {
        if (Lifetime.IsActive) throw new InvalidOperationException("在场实体不能重新绑定数据。");
        _binding.Bind(template, data, restore);
    }

    /// <summary>出场前复原，确保 OnSpawn 获取就绪实例。</summary>
    public override void PrepareSpawn()
    {
        base.PrepareSpawn();
        _binding.Restore();
    }
}
