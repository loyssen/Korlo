using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>
    /// 数据模块逻辑核（引擎无关）：预加载清单 + 注册时机的编排 + 类型查询。
    /// 数据注册表本身归架构（<see cref="IArchitecture.RegisterData(Type,IData)"/>）；
    /// 本核只解决「什么时候注册」与「按运行时类型取回来」，供纯 C# 模块与 Unity 模块组件共用。
    /// </summary>
    public class DataModuleCore
    {
        private readonly List<IData> _preloaded = new();

        /// <summary>登记一条预加载数据（模块初始化的子级注册阶段之前调用）。</summary>
        public void Preload(IData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            _preloaded.Add(data);
        }

        /// <summary>把登记过的数据一次性注册进架构（幂等：注册后清空清单）。</summary>
        public void RegisterAll(IArchitecture architecture)
        {
            if (architecture == null) throw new ArgumentNullException(nameof(architecture));
            for (var i = 0; i < _preloaded.Count; i++)
                architecture.RegisterData(_preloaded[i].GetType(), _preloaded[i]);
            _preloaded.Clear();
        }

        /// <summary>按运行时类型取数据（未注册返回 null）。</summary>
        public IData? GetByType(IArchitecture architecture, Type dataType)
        {
            if (architecture == null) throw new ArgumentNullException(nameof(architecture));
            if (dataType == null) throw new ArgumentNullException(nameof(dataType));
            return architecture.GetByType(dataType) as IData;
        }
    }
}
