using Godot;
using Korlo.GodotGame;
using Korlo.Core;

namespace Korlo.Demo;

/// <summary>
/// 游戏的架构入口节点（场景根 GameManager 挂载）。
/// 桩类形态：场景引用的脚本必须位于主程序集（引擎游戏模式只注册主程序集的脚本类），
/// 框架节点基类（KorloGodot 库）经继承进入场景——游戏层在此类上补游戏级配置/扩展。
/// </summary>
[GlobalClass]
public partial class GameManager : ArchitectureViewNode
{
    /// <summary>游戏初始化所需工具；保持显式清单，不扫描程序集。</summary>
    protected override Type[] UtilityTypes => new[] { typeof(GameParams) };

    /// <summary>引擎侧读取管线产物，Core 参数工具只解析内容。</summary>
    protected override void ConfigureUtilities(IArchitecture architecture)
    {
        const string path = "res://GameData/GameParams.json";
        using var file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read)
            ?? throw new InvalidOperationException($"无法打开游戏参数 {path}：{Godot.FileAccess.GetOpenError()}");
        architecture.GetUtility<GameParams>().LoadJson(file.GetAsText());
    }

    /// <summary>装配完成后打开常驻 HUD。</summary>
    protected override void OnAssembled()
    {
        if (Godot.OS.GetCmdlineUserArgs().Contains("--actor-contract-probe"))
        {
            try
            {
                ActorContractProbe.Run(GetArchitecture().GetModule<PawnModule>());
                GetTree().Quit(0);
            }
            catch (Exception error)
            {
                Godot.GD.PushError(error.ToString());
                GetTree().Quit(1);
            }
            return;
        }
        GetArchitecture().GetModule<GameViewModule>().OpenView<HudView>();
    }
}
