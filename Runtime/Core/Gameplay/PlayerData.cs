namespace Korlo.Core
{

    /// <summary>玩家数据抽象。Points = 生存点数（约束属性，默认 0）。</summary>
    public abstract class AbstractPlayerData : AbstractData
    {
        /// <summary>
        /// 生存点数。对玩家是可消耗资源，对全局（[0] 槽位）可作难度适配等用途。
        /// </summary>
        public ConstraintsProperty<int> Points = new(0);

        protected override void OnInit()
        {
        }
    }

    /// <summary>玩家数据默认实现（游戏层按需继承扩展）。</summary>
    public class PlayerData : AbstractPlayerData
    {
    }
}
