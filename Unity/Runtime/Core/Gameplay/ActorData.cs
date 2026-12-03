namespace Korlo.Core
{

    /// <summary>
    /// 物体数据单元。游戏世界一草一木的数据载体：
    /// 模板（静态出厂数据，灌装进 <see cref="GameplayData"/>）与实例（运行时注册/注销）共用此基类；
    /// Id 为模板键/实例键，Name 为展示名。数据管线的生成类（Generated C#）继承此类。
    /// </summary>
    public class ActorData
    {
        /// <summary>ID：模板键/实例键（Actor 数量多，需要 id 区分个体）。</summary>
        public string Id = string.Empty;

        /// <summary>名称。</summary>
        public string Name = string.Empty;
    }
}
