using Godot;
using Korlo.Core;

namespace Korlo.GodotGame;

/// <summary>
/// 视图节点基类（对应 Unity 版 ViewBase）：挂在视觉模块区域（Global/P1~PN）下，
/// 由 ViewModuleNode 扫描注册；开合联动 Visible，生命周期四回调（OnOpen/OnShow/OnClose/OnHide）。
/// 具备 IController 能力（视图是表现层——按钮等引擎信号在此关口翻译为命令/事件）。
/// </summary>
public partial class ViewNode : Control, IView, IController
{
    private bool _isOpenState;

    /// <summary>开合状态（注册表管理；联动 Visible——对应 Unity 版 SetActive 语义）。</summary>
    public bool IsOpenState
    {
        get => _isOpenState;
        set
        {
            _isOpenState = value;
            Visible = value;
        }
    }

    public int PlayerId { get; set; }

    public IArchitecture GetArchitecture() =>
        Korlo.Core.Architecture.Interface
        ?? throw new InvalidOperationException("Architecture.Interface 未赋值——场景根需要 ArchitectureViewNode 先完成装配。");

    public virtual void OnOpen()
    {
    }

    public virtual void OnShow()
    {
    }

    public virtual void OnClose()
    {
    }

    public virtual void OnHide()
    {
    }
}
