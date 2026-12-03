using System;
namespace Korlo.Core
{

    /// <summary>
    /// 数据层接口（对应 QF 的 IModel）。数据定义与增删查改，
    /// 能力：获取 Utility、发送 Event（状态变更通知上层）。
    /// </summary>
    public interface IData : IBelongToArchitecture, ICanSetArchitecture, ICanGetUtility, ICanSendEvent,
        IInitializable
    {
    }

    /// <summary>
    /// 数据基类。子类实现 <see cref="OnInit"/> 定义初始化（灌装）逻辑。
    /// </summary>
    public abstract class AbstractData : IData
    {
        private IArchitecture? _architecture;

        IArchitecture IBelongToArchitecture.GetArchitecture() =>
            _architecture ?? throw new InvalidOperationException("数据尚未注册到架构，无法获取 Architecture。");

        void ICanSetArchitecture.SetArchitecture(IArchitecture architecture) => _architecture = architecture;

        public bool Initialized { get; set; }

        void IInitializable.Init() => OnInit();

        void IInitializable.Deinit() => OnDeinit();

        /// <summary>索引条件支持：按名称重定向子数据对象（路径 <c>类型名*.成员</c> 消费）。</summary>
        public virtual object? GetSubModel(string index) => null;

        /// <summary>索引条件支持：子数据对象类型（供条件系统解析路径类型名）。</summary>
        public virtual Type? GetSubModelType() => null;

        /// <summary>数据初始化（灌装模板/恢复持久化状态等）。默认空——数据管线生成类不实现此方法也能编译。</summary>
        protected virtual void OnInit() { }

        protected virtual void OnDeinit() { }
    }
}
