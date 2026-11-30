using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>
    /// 数据模块基类（纯 C# 形态）——数据注册与查询中心，对标 KFramework 的 DataModule。
    ///
    /// 架构层本来就持有 IData 注册表，本类补模块层缺的两件事：
    /// 1. 预加载清单——<see cref="Preload"/> 登记的数据在子级系统注册前进入架构，
    ///    使子系统 OnInit 与条件系统（propertyPath 按类型短名解析）立即可用；
    /// 2. 按类型的便捷查询与清单枚举——联调观测与编辑器校验用，业务代码仍走 GetData&lt;T&gt;()。
    ///
    /// 持久化参数（后台配置/玩家参数）以 IData 形态登记，注册后即可 GetData&lt;T&gt;() 访问。
    /// </summary>
    public abstract class DataModuleBase : ModuleBase
    {
        private readonly DataModuleCore _core = new();

        /// <summary>数据编排逻辑核（Unity 模块组件复用同一实现）。</summary>
        public DataModuleCore Core => _core;

        /// <summary>登记一条预加载数据（模块子级系统注册前调用；注册后条件系统即可引用）。</summary>
        protected void Preload(IData data) => _core.Preload(data);

        /// <summary>登记一批预加载数据。</summary>
        protected void PreloadRange(IEnumerable<IData> data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            foreach (var item in data) _core.Preload(item);
        }

        protected override void OnBeforeRegisterChildren(IArchitecture architecture) =>
            _core.RegisterAll(architecture);

        /// <summary>按类型取数据（等同 this.GetData&lt;T&gt;()，模块内语义更直白）。</summary>
        public TData Get<TData>() where TData : class, IData => this.GetData<TData>();

        /// <summary>按运行时类型取数据（编辑器校验/通用工具用）。</summary>
        public IData? GetByType(Type dataType) =>
            _core.GetByType(((IBelongToArchitecture)this).GetArchitecture(), dataType);

        /// <summary>已注册的数据类型清单（调试观测）。</summary>
        public IEnumerable<Type> RegisteredTypes =>
            ((IBelongToArchitecture)this).GetArchitecture().GetRegisteredDataTypes();
    }
}
