namespace Korlo.Core
{

    /// <summary>逐帧驱动标记。实现 <see cref="IUpdate"/>/<see cref="ILateUpdate"/> 后经引擎适配层的更新分发节点注册。</summary>
    public interface ITick
    {
    }

    /// <summary>逐帧更新（delta 单位秒，由引擎适配层传入）。</summary>
    public interface IUpdate : ITick
    {
        void OnUpdate(double delta);
    }

    /// <summary>逐帧后期更新（在全部 OnUpdate 之后执行；Unity LateUpdate 的引擎无关对应物）。</summary>
    public interface ILateUpdate : ITick
    {
        void OnLateUpdate(double delta);
    }
}
