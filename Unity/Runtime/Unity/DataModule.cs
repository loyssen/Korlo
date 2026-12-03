using System;
using Korlo.Core;
using UnityEngine;

namespace Korlo.Unity
{
    /// <summary>
    /// 数据模块组件（对应核心 <see cref="DataModuleBase"/>，即 KFramework 的 DataModule）。
    /// Inspector 里挂实现 IData 的组件；模块初始化时在子级系统注册前进入架构，
    /// 使子系统 OnInit 与条件系统（propertyPath 按类型短名解析）立即可用。
    /// <para>纯 C# 数据对象（AbstractData 子类）走代码入口 Register 登记。</para>
    /// </summary>
    public class DataModule : ModuleNode
    {
        [Tooltip("场景里实现 IData 的组件，按列表顺序预加载")]
        [SerializeField]
        private MonoBehaviour[] _dataSources = Array.Empty<MonoBehaviour>();

        private readonly DataModuleCore _core = new();

        /// <summary>数据编排逻辑核（代码装配时可直接使用）。</summary>
        public DataModuleCore Core => _core;

        /// <summary>登记一条数据（须在架构 Initialize 之前调用）。</summary>
        public void Register(IData data)
        {
            if (Initialized)
                throw new InvalidOperationException(
                    $"[{GetType().Name}] 模块已初始化，不能再登记数据（预加载发生在子级系统注册之前）。");
            _core.Preload(data);
        }

        protected override void OnBeforeRegisterChildren(IArchitecture architecture)
        {
            for (var i = 0; i < _dataSources.Length; i++)
            {
                if (_dataSources[i] is IData data)
                {
                    _core.Preload(data);
                    continue;
                }

                throw new InvalidOperationException(
                    $"[{GetType().Name}] 第 {i + 1} 个数据槽位没有实现 IData——检查 Inspector 引用。");
            }

            _core.RegisterAll(architecture);
            base.OnBeforeRegisterChildren(architecture);
        }
    }
}
