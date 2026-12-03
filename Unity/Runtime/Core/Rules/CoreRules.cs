namespace Korlo.Core
{

    /// <summary>归属架构标记。实现者持有架构引用，是所有能力接口的根。</summary>
    public interface IBelongToArchitecture
    {
        IArchitecture GetArchitecture();
    }

    /// <summary>可被注入架构引用（注册时由中枢调用）。</summary>
    public interface ICanSetArchitecture
    {
        void SetArchitecture(IArchitecture architecture);
    }

    /// <summary>具备初始化/反初始化生命周期（由架构中枢编排调用）。</summary>
    public interface IInitializable
    {
        /// <summary>是否已完成初始化（中枢在调用 Init 后置位）。</summary>
        bool Initialized { get; set; }

        void Init();

        void Deinit();
    }
}
