namespace Korlo.Core
{

    /// <summary>
    /// 表现层能力接口（纯 C# 标记）。接收输入、状态变化时的表现；
    /// 引擎适配层的 Controller 基类（Node 形态）实现此接口。
    /// 能力：发送 Command/Query/Event、注册事件、获取 Module/System/Data/Utility。
    /// </summary>
    public interface IController : IBelongToArchitecture, ICanSendCommand, ICanSendEvent, ICanSendQuery,
        ICanRegisterEvent, ICanGetModule, ICanGetSystem, ICanGetData, ICanGetUtility
    {
    }

    /// <summary>工具层标记接口。基础设施（存储/序列化/网络/SDK 封装），无生命周期、无架构感知。</summary>
    public interface IUtility
    {
    }
}
