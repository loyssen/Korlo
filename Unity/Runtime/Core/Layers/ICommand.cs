using System;
namespace Korlo.Core
{

    /// <summary>
    /// 命令接口。Controller 变更 System/Data 状态的唯一通道；命令对象本身不可有状态。
    /// 能力：获取 System/Data/Utility、发送 Command/Query/Event。
    /// GC 纪律：每次发送分配一个命令实例（Gen0）——命令用于**离散动作**
    /// （投币/结算/切换）；高频路径（逐帧/逐弹）走 System 直调或 struct 架构事件（零分配）。
    /// </summary>
    public interface ICommand : IBelongToArchitecture, ICanSetArchitecture, ICanGetSystem, ICanGetData,
        ICanGetUtility, ICanSendEvent, ICanSendCommand, ICanSendQuery
    {
        void Execute();
    }

    /// <summary>带返回值的命令接口。</summary>
    public interface ICommand<TResult> : IBelongToArchitecture, ICanSetArchitecture, ICanGetSystem,
        ICanGetData, ICanGetUtility, ICanSendEvent, ICanSendCommand, ICanSendQuery
    {
        TResult Execute();
    }

    public abstract class AbstractCommand : ICommand
    {
        private IArchitecture? _architecture;

        IArchitecture IBelongToArchitecture.GetArchitecture() =>
            _architecture ?? throw new InvalidOperationException("命令尚未绑定架构（需经 SendCommand 发送）。");

        void ICanSetArchitecture.SetArchitecture(IArchitecture architecture) => _architecture = architecture;

        void ICommand.Execute() => OnExecute();

        protected abstract void OnExecute();
    }

    public abstract class AbstractCommand<TResult> : ICommand<TResult>
    {
        private IArchitecture? _architecture;

        IArchitecture IBelongToArchitecture.GetArchitecture() =>
            _architecture ?? throw new InvalidOperationException("命令尚未绑定架构（需经 SendCommand 发送）。");

        void ICanSetArchitecture.SetArchitecture(IArchitecture architecture) => _architecture = architecture;

        TResult ICommand<TResult>.Execute() => OnExecute();

        protected abstract TResult OnExecute();
    }
}
