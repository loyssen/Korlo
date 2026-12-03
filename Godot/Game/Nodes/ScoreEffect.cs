using Godot;
using Korlo.GodotGame;

namespace Korlo.Demo;

/// <summary>
/// 得分飘字特效：击杀位置上浮淡出（0.8 秒），播完自动回池。
/// 演出驱动用节点自身 _Process（池租出时进程已恢复）。
/// </summary>
public partial class ScoreEffect : EffectNode
{
    private const float Duration = 0.8f;
    private const float RiseSpeed = 90f;

    private float _elapsed;
    private string _text = "+10";

    public override bool IsEffectEnded => _elapsed >= Duration;

    public override void OnSpawn() => _elapsed = 0; // 池复用重置（否则上次残留 ≥ 时长，入队即被判已结束）

    public void Setup(string text, Vector2 position)
    {
        _text = text;
        Position = position;
        _elapsed = 0;
    }

    public override void Play()
    {
        _elapsed = 0;
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;

        _elapsed += (float)delta;
        Position += new Vector2(0, -RiseSpeed * (float)delta);
        QueueRedraw(); // 淡出动画逐帧重绘

        if (_elapsed >= Duration)
            Recycle(); // 回池（隐藏停进程，下次租用复用）
    }

    public override void _Draw()
    {
        var font = ThemeDB.FallbackFont;
        var alpha = 1.0f - MathF.Min(1.0f, _elapsed / Duration);
        DrawString(font, new Vector2(-20, 0), _text,
            HorizontalAlignment.Center, width: 40,
            modulate: new Color(1f, 0.85f, 0.2f, alpha));
    }
}
