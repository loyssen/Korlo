using System;
namespace Korlo.Core
{

    /// <summary>
    /// 玩法系统契约（模块收集/分配的消费者视角）。两种宿主形态共用：
    /// 纯 C# 的 <see cref="GameplaySystem"/>（经 AbstractSystem）与引擎适配层的节点形态
    /// （如 Korlo.GodotGame 的 GameplaySystemNode）。模块经本接口枚举声明、分配/释放从实例视图。
    /// 成员为框架编排口，游戏代码不应直接调用 Assign/Release 或改写 DataReady。
    /// </summary>
    public interface IGameplaySystem
    {
        /// <summary>本系统所属数据域类型（多域路由键；泛型形态返回 typeof(T)，非泛型为 null）。</summary>
        Type? DomainType { get; }

        /// <summary>消费的物体数据类型声明（数据依赖面；空数组 = 纯玩家数据玩法）。</summary>
        Type[] UsedActorTypes { get; }

        /// <summary>数据就绪校验结果（模块收集时写入）。</summary>
        bool DataReady { get; set; }

        /// <summary>分配从实例数据视图（模块 CollectAndAssign 调用）。</summary>
        void AssignDataView(GameplayData view);

        /// <summary>释放从实例（模块注销路径调用；释放后可 Recollect 重新分配）。</summary>
        void ReleaseDataView();
    }
}
