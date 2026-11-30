using System;
namespace Korlo.Core
{

    // ---- 发送能力标记接口 ----
    // 分层规则：Controller 变更 System/Data 状态必须走 Command（Query 只读）；
    // System/Data 状态变更通知 Controller 必须走 Event。

    public interface ICanSendCommand : IBelongToArchitecture
    {
    }

    public interface ICanSendEvent : IBelongToArchitecture
    {
    }

    public interface ICanSendQuery : IBelongToArchitecture
    {
    }

    public interface ICanRegisterEvent : IBelongToArchitecture
    {
    }

    /// <summary>发送能力扩展：this.SendCommand / SendQuery / SendEvent / RegisterEvent。</summary>
    public static class CanSendExtensions
    {
        public static void SendCommand<TCommand>(this ICanSendCommand self) where TCommand : ICommand, new() =>
            self.GetArchitecture().SendCommand<TCommand>();

        public static void SendCommand<TCommand>(this ICanSendCommand self, TCommand command)
            where TCommand : ICommand =>
            self.GetArchitecture().SendCommand(command);

        public static TResult SendCommand<TResult>(this ICanSendCommand self, ICommand<TResult> command) =>
            self.GetArchitecture().SendCommand(command);

        public static TResult SendQuery<TResult>(this ICanSendQuery self, IQuery<TResult> query) =>
            self.GetArchitecture().SendQuery(query);

        public static void SendEvent<TEvent>(this ICanSendEvent self) where TEvent : new() =>
            self.GetArchitecture().SendEvent<TEvent>();

        public static void SendEvent<TEvent>(this ICanSendEvent self, TEvent e) =>
            self.GetArchitecture().SendEvent(e);

        public static IUnRegister RegisterEvent<TEvent>(this ICanRegisterEvent self, Action<TEvent> onEvent) =>
            self.GetArchitecture().RegisterEvent(onEvent);

        public static void UnRegisterEvent<TEvent>(this ICanRegisterEvent self, Action<TEvent> onEvent) =>
            self.GetArchitecture().UnRegisterEvent(onEvent);
    }
}
