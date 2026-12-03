using System;
namespace Korlo.Core
{

    /// <summary>
    /// 系统层接口。多表现层共享的业务逻辑容器，
    /// 能力：获取 Module/System/Data/Utility、收发 Event、注册监听
    /// （Module 与 System 可互相获取协作——对应 Unity 版设计约定）。
    /// </summary>
    public interface ISystem : IBelongToArchitecture, ICanSetArchitecture, ICanGetModule, ICanGetSystem,
        ICanGetData, ICanGetUtility, ICanRegisterEvent, ICanSendEvent, IInitializable
    {
    }

    /// <summary>
    /// 系统基类（纯 C# 版）。子类实现 <see cref="OnInit"/>；
    /// 场景挂载形态（Node 版 System）由引擎适配层提供。
    /// </summary>
    public abstract class AbstractSystem : ISystem
    {
        private IArchitecture? _architecture;

        IArchitecture IBelongToArchitecture.GetArchitecture() =>
            _architecture ?? throw new InvalidOperationException("系统尚未注册到架构，无法获取 Architecture。");

        void ICanSetArchitecture.SetArchitecture(IArchitecture architecture) => _architecture = architecture;

        public bool Initialized { get; set; }

        void IInitializable.Init() => OnInit();

        void IInitializable.Deinit() => OnDeinit();

        protected abstract void OnInit();

        protected virtual void OnDeinit() { }
    }
}
