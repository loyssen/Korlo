namespace Korlo.Core
{

    /// <summary>
    /// 按钮三态：本帧按下（Pressed）、按住（Held）、本帧抬起（Released），外加长按。
    /// 语义约定：<see cref="Tick"/> 每帧调用一次；<see cref="Pressed"/>/<see cref="Released"/> 只在状态切换的当帧为 true。
    /// </summary>
    public sealed class ButtonState
    {
        /// <summary>当前是否按住。</summary>
        public bool Held { get; private set; }

        /// <summary>本帧是否刚按下（Held 由 false → true 的那一帧）。</summary>
        public bool Pressed { get; private set; }

        /// <summary>本帧是否刚抬起（Held 由 true → false 的那一帧）。</summary>
        public bool Released { get; private set; }

        /// <summary>本次按住的累计时长（秒；抬起即归零）。</summary>
        public float HeldSeconds { get; private set; }

        /// <summary>本次按住是否已经触发过长按（长按只触发一次，抬起后重置）。</summary>
        public bool LongPressFired { get; private set; }

        /// <summary>
        /// 推进一帧。长按阈值 &lt;= 0 表示不检测长按。
        /// 返回「本帧刚触发长按」——长按只在该帧为 true，按住期间不会每帧重复。
        /// </summary>
        public bool Tick(bool down, float deltaTime, float longPressSeconds = 0f)
        {
            Pressed = down && !Held;
            Released = !down && Held;
            Held = down;

            if (!down)
            {
                HeldSeconds = 0f;
                LongPressFired = false;
                return false;
            }

            HeldSeconds += deltaTime > 0f ? deltaTime : 0f;
            if (longPressSeconds > 0f && !LongPressFired && HeldSeconds >= longPressSeconds)
            {
                LongPressFired = true;
                return true;
            }

            return false;
        }

        /// <summary>该动作是否被禁用（持续按住但已触发长按，用于长按后不再重复响应单击）。</summary>
        public bool IsLongPressHeld => LongPressFired && Held;
    }

    /// <summary>
    /// 轴值：本帧原始值 + 上一帧值（用于判断方向切换与死区）。
    /// 归一化与死区由设备实现处理，本类只存值。
    /// </summary>
    public sealed class AxisState
    {
        /// <summary>本帧值。</summary>
        public float Value { get; private set; }

        /// <summary>上一帧值。</summary>
        public float Previous { get; private set; }

        /// <summary>是否刚跨过零（方向反转的一帧）。</summary>
        public bool FlippedSign { get; private set; }

        /// <summary>推进一帧。</summary>
        public void Set(float value)
        {
            // 与"上一帧的值"比较（Value 还是旧值），再把上一帧记到 Previous
            FlippedSign = (value > 0f && Value < 0f) || (value < 0f && Value > 0f);
            Previous = Value;
            Value = value;
        }
    }
}
