using Korlo.Core;

namespace Korlo.GodotGame;

/// <summary>
/// 玩法系统泛型节点形态——T 为本系统所属玩家数据域（GameplayData 子类，注册为 IData）。
/// OnInit 密封（防覆盖丢绑定），子系统初始化入口为 <see cref="OnDomainBound"/>
/// （届时 DataView 与 Domain 均已就绪）——与 Core 的 GameplaySystem&lt;T&gt; 同款防陷阱设计。
/// 注：泛型类不可挂 [GlobalClass]（Godot 脚本须为具体类型）——场景挂载用具体子类。
/// </summary>
public abstract partial class GameplaySystemNode<T> : GameplaySystemNode where T : GameplayData
{
    /// <summary>本系统所属玩家数据域（强类型；OnInit 绑定）。</summary>
    protected T? Domain;

    public override Type? DomainType => typeof(T);

    protected sealed override void OnInit()
    {
        Domain = this.GetData<T>();
        OnDomainBound();
    }

    /// <summary>域绑定完成后的子系统初始化入口（DataView 与 Domain 均已就绪）。</summary>
    protected virtual void OnDomainBound()
    {
    }
}
