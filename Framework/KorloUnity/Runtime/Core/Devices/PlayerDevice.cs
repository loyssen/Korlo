using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>
    /// 玩家设备包装器（对标 KFramework 的 PlayerDevice）：把「硬件输入」翻译成「语义动作」。
    ///
    /// 玩法只问 <c>device.Button("Confirm").Pressed</c> / <c>device.Axis("Pan").Value</c>，
    /// 不关心按的是键、屏还是手柄键——平台差异在设备实现里解决，不在玩法里分叉。
    /// 内置：按钮三态、轴值、长按检测、动作回调、控制命令下发（震动等副作用）。
    /// </summary>
    public sealed class PlayerDevice
    {
        private readonly Dictionary<string, ButtonState> _buttons = new(StringComparer.Ordinal);
        private readonly Dictionary<string, AxisState> _axes = new(StringComparer.Ordinal);
        private readonly Dictionary<string, bool> _rawButtons = new(StringComparer.Ordinal);
        private readonly Dictionary<string, float> _rawAxes = new(StringComparer.Ordinal);

        /// <summary>长按阈值（秒；&lt;= 0 关闭长按检测）。</summary>
        public float LongPressSeconds { get; set; } = 0.8f;

        /// <summary>长按触发回调（动作名）。</summary>
        public event Action<string>? LongPressed;

        /// <summary>动作按下回调（动作名，本帧按下时触发）。</summary>
        public event Action<string>? ButtonPressed;

        /// <summary>控制命令接收方（震动/灯效等副作用；未接时调用报错而不是静默丢弃）。</summary>
        public Action<string>? ControlSink { get; set; }

        /// <summary>取按钮状态（首次访问自动创建；由 <see cref="SetButton"/> + <see cref="Tick"/> 推进）。</summary>
        public ButtonState Button(string action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (_buttons.TryGetValue(action, out var state)) return state;
            state = new ButtonState();
            _buttons[action] = state;
            return state;
        }

        /// <summary>取轴状态（首次访问自动创建）。</summary>
        public AxisState Axis(string action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (_axes.TryGetValue(action, out var state)) return state;
            state = new AxisState();
            _axes[action] = state;
            return state;
        }

        /// <summary>设备层上报按钮原始状态（适配层在输入回调里调用）。</summary>
        public void SetButton(string action, bool down) => _rawButtons[action ?? throw new ArgumentNullException(nameof(action))] = down;

        /// <summary>设备层上报轴原始值。</summary>
        public void SetAxis(string action, float value) => _rawAxes[action ?? throw new ArgumentNullException(nameof(action))] = value;

        /// <summary>推进一帧：原始状态 → 三态/长按 → 触发回调。</summary>
        public void Tick(float deltaTime)
        {
            foreach (var pair in _rawButtons)
            {
                var state = Button(pair.Key);

                if (state.Tick(pair.Value, deltaTime, LongPressSeconds))
                    LongPressed?.Invoke(pair.Key);   // 只在触发的那一帧

                if (state.Pressed) ButtonPressed?.Invoke(pair.Key);
            }

            foreach (var pair in _rawAxes)
                Axis(pair.Key).Set(pair.Value);
        }

        /// <summary>下发控制命令（震动/灯效等）；未接接收方时报错，避免「以为震了其实没震」。</summary>
        public void SendControl(string command)
        {
            if (string.IsNullOrEmpty(command)) throw new ArgumentException("控制命令不能为空。", nameof(command));
            if (ControlSink == null)
                throw new InvalidOperationException($"控制命令「{command}」没有接收方（ControlSink 未接）。");
            ControlSink(command);
        }

        /// <summary>清空全部动作状态（切场景/断连时用）。</summary>
        public void Reset()
        {
            _rawButtons.Clear();
            _rawAxes.Clear();
            foreach (var state in _buttons.Values) state.Tick(false, 0f);
            foreach (var state in _axes.Values) state.Set(0f);
        }
    }
}
