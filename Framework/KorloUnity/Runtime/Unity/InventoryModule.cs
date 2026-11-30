using Korlo.Core;
using UnityEngine;

namespace Korlo.Unity
{
    /// <summary>
    /// 背包模块组件（对标 KFramework 的 InventoryModule）：
    /// 初始化时把 <see cref="InventoryModel"/> 预加载进架构，场景里的
    /// <see cref="InventorySystemBase"/> 子类即可在 OnInit 内取到容器。
    /// <para>Pawn 回收时必须调用系统的 Release，避免池化对象当字典键泄漏。</para>
    /// </summary>
    public class InventoryModule : ModuleNode
    {
        /// <summary>全局背包容器（模块自持，注册为 IData）。</summary>
        public InventoryModel Model { get; } = new();

        protected override void OnBeforeRegisterChildren(IArchitecture architecture)
        {
            architecture.RegisterData(typeof(InventoryModel), Model);
            base.OnBeforeRegisterChildren(architecture);
        }
    }
}
