using Godot;
using Korlo.Core;

namespace Korlo.GodotGame;

/// <summary>架构事件注销句柄的节点生命周期扩展。</summary>
public static class UnRegisterExtensions
{
    /// <summary>
    /// 节点退出场景树时自动注销（C# 委托不随节点销毁断开——泄漏与死节点调用防护，
    /// 补齐 Godot 信号"随节点死亡自动断连"的白送能力）。
    /// </summary>
    /// <example>
    /// <code>
    /// this.RegisterEvent&lt;PlayerDiedEvent&gt;(OnPlayerDied).UnRegisterWhenNodeExitTree(this);
    /// </code>
    /// </example>
    public static IUnRegister UnRegisterWhenNodeExitTree(this IUnRegister unRegister, Node node)
    {
        node.TreeExiting += OnExit;
        return unRegister;

        void OnExit()
        {
            node.TreeExiting -= OnExit;
            unRegister.UnRegister();
        }
    }
}
