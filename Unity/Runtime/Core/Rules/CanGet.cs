namespace Korlo.Core
{

    // ---- 获取能力标记接口：空标记 + 扩展方法提供人体工学 ----
    // 分层规则：上层可直接获取下层（Controller→Module/System→Data→Utility），下层不可获取上层。

    public interface ICanGetModule : IBelongToArchitecture
    {
    }

    public interface ICanGetSystem : IBelongToArchitecture
    {
    }

    public interface ICanGetData : IBelongToArchitecture
    {
    }

    public interface ICanGetUtility : IBelongToArchitecture
    {
    }

    /// <summary>获取能力扩展：this.GetModule&lt;T&gt;() / GetSystem / GetData / GetUtility。</summary>
    public static class CanGetExtensions
    {
        public static TModule GetModule<TModule>(this ICanGetModule self) where TModule : class, IModule =>
            self.GetArchitecture().GetModule<TModule>();

        public static TSystem GetSystem<TSystem>(this ICanGetSystem self) where TSystem : class, ISystem =>
            self.GetArchitecture().GetSystem<TSystem>();

        public static TData GetData<TData>(this ICanGetData self) where TData : class, IData =>
            self.GetArchitecture().GetData<TData>();

        public static TUtility GetUtility<TUtility>(this ICanGetUtility self) where TUtility : class, IUtility =>
            self.GetArchitecture().GetUtility<TUtility>();
    }
}
