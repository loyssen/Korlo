using System;
namespace Korlo.Core
{

    /// <summary>实体的强类型数据绑定；模板固定，实例由实体与系统共享，注册归玩法模块。</summary>
    public sealed class ActorBinding<T> where T : ActorData
    {
        private T? _template;
        private T? _data;
        private Action<T, T>? _restore;

        /// <summary>是否已绑定。</summary>
        public bool IsBound => _data != null;
        /// <summary>固定模板，只读约定；不可修改其成员。</summary>
        public T Template => _template ?? throw new InvalidOperationException("实体尚未绑定模板。");
        /// <summary>独立运行实例；系统与实体使用同一引用。</summary>
        public T Data => _data ?? throw new InvalidOperationException("实体尚未绑定数据。");

        /// <summary>绑定独立实例及复原函数；函数负责可变嵌套字段的复制，不得修改模板。</summary>
        public void Bind(T template, T data, Action<T, T> restore)
        {
            if (template == null) throw new ArgumentNullException(nameof(template));
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (restore == null) throw new ArgumentNullException(nameof(restore));
            if (ReferenceEquals(template, data))
                throw new ArgumentException("模板与运行实例不能是同一对象。", nameof(data));
            _template = template;
            _data = data;
            _restore = restore;
        }

        /// <summary>就地复原，保留运行实例标识；无反射、无隐式浅拷贝。</summary>
        public void Restore()
        {
            var data = Data;
            var id = data.Id;
            try { _restore!(Template, data); }
            finally { data.Id = id; }
        }
    }
}
