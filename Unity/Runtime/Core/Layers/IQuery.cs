using System;
namespace Korlo.Core
{

    /// <summary>
    /// 查询接口（只读）。Controller/System 查询数据不改状态；
    /// 能力：获取 System/Data、发送 Query。
    /// </summary>
    public interface IQuery<TResult> : IBelongToArchitecture, ICanSetArchitecture, ICanGetData,
        ICanGetSystem, ICanSendQuery
    {
        TResult Do();
    }

    public abstract class AbstractQuery<TResult> : IQuery<TResult>
    {
        private IArchitecture? _architecture;

        IArchitecture IBelongToArchitecture.GetArchitecture() =>
            _architecture ?? throw new InvalidOperationException("查询尚未绑定架构（需经 SendQuery 发送）。");

        void ICanSetArchitecture.SetArchitecture(IArchitecture architecture) => _architecture = architecture;

        public TResult Do() => OnDo();

        protected abstract TResult OnDo();
    }
}
