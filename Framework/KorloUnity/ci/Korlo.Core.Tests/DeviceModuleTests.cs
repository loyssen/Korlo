using Korlo.Core;

namespace KorloCore.Tests;

/// <summary>按钮三态与长按：语义边界是「状态切换只在当帧为 true」。</summary>
public class ButtonStateTests
{
    [Fact]
    public void Tick_ProducesPressedHeldReleased_InOrder()
    {
        var state = new ButtonState();

        state.Tick(true, 0.016f);
        Assert.True(state.Pressed);
        Assert.True(state.Held);
        Assert.False(state.Released);

        state.Tick(true, 0.016f);
        Assert.False(state.Pressed);   // 按住第二帧不再算「刚按下」
        Assert.True(state.Held);

        state.Tick(false, 0.016f);
        Assert.False(state.Pressed);
        Assert.False(state.Held);
        Assert.True(state.Released);
        Assert.Equal(0f, state.HeldSeconds);
    }

    [Fact]
    public void LongPress_FiresOncePerPress()
    {
        var state = new ButtonState();
        const float threshold = 0.1f;

        state.Tick(true, 0.05f, threshold);
        Assert.False(state.LongPressFired);

        state.Tick(true, 0.06f, threshold);   // 累计 0.11 > 0.1
        Assert.True(state.LongPressFired);
        Assert.True(state.IsLongPressHeld);

        state.Tick(true, 0.5f, threshold);    // 仍按住，不重复触发
        Assert.True(state.LongPressFired);

        state.Tick(false, 0.016f, threshold); // 抬起后重置
        Assert.False(state.LongPressFired);
    }

    [Fact]
    public void Axis_TracksFlipSign()
    {
        var axis = new AxisState();
        axis.Set(0.5f);
        axis.Set(-0.5f);
        Assert.True(axis.FlippedSign);

        axis.Set(-0.4f);
        Assert.False(axis.FlippedSign);
    }
}

/// <summary>玩家设备：语义动作层，玩法不碰具体按键。</summary>
public class PlayerDeviceTests
{
    [Fact]
    public void Tick_MapsRawButtonsToActions_AndRaisesPressed()
    {
        var device = new PlayerDevice { LongPressSeconds = 0f };
        var pressed = new List<string>();
        device.ButtonPressed += action => pressed.Add(action);

        device.SetButton("Confirm", true);
        device.Tick(0.016f);

        Assert.True(device.Button("Confirm").Held);
        Assert.Equal(new[] { "Confirm" }, pressed);

        device.Tick(0.016f);
        Assert.Equal(new[] { "Confirm" }, pressed); // 只触发一次
    }

    [Fact]
    public void Tick_RaisesLongPressed()
    {
        var device = new PlayerDevice { LongPressSeconds = 0.05f };
        var longPressed = new List<string>();
        device.LongPressed += action => longPressed.Add(action);

        device.SetButton("Fire", true);
        device.Tick(0.04f);
        Assert.Empty(longPressed);

        device.Tick(0.04f);
        Assert.Equal(new[] { "Fire" }, longPressed);
    }

    [Fact]
    public void SendControl_WithoutSink_Throws()
    {
        var device = new PlayerDevice();
        Assert.Throws<InvalidOperationException>(() => device.SendControl("vibrate"));
    }

    [Fact]
    public void SendControl_WithSink_Forwards()
    {
        var device = new PlayerDevice();
        var commands = new List<string>();
        device.ControlSink = commands.Add;

        device.SendControl("vibrate");

        Assert.Equal(new[] { "vibrate" }, commands);
    }
}

/// <summary>设备模块：需求汇总与缺失暴露（不静默兜底成默认设备）。</summary>
public class DeviceModuleCoreTests
{
    private class FakeDevice : IDevice
    {
        public DeviceType Type { get; init; } = DeviceType.Keyboard;
        public bool Connected => true;
    }

    [Fact]
    public void MissingDevices_ReportsRequiredButAbsent()
    {
        var core = new DeviceModuleCore();
        core.Require(DeviceType.Keyboard);
        core.Require(DeviceType.Touch);

        Assert.Contains(DeviceType.Keyboard, core.MissingDevices);
        Assert.Contains(DeviceType.Touch, core.MissingDevices);

        core.Register(new FakeDevice());

        Assert.DoesNotContain(DeviceType.Keyboard, core.MissingDevices);
        Assert.Contains(DeviceType.Touch, core.MissingDevices);
    }

    [Fact]
    public void Player_IsCreatedOncePerId_AndTicked()
    {
        var core = new DeviceModuleCore();
        var p1 = core.Player("p1");

        p1.SetButton("Confirm", true);
        core.Tick(0.016f);

        Assert.Same(p1, core.Player("p1"));
        Assert.True(core.Player("p1").Button("Confirm").Held);
        Assert.False(core.Player("p2").Button("Confirm").Held);
    }
}
