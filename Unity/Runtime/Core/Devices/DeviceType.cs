using System;
namespace Korlo.Core
{

    /// <summary>设备类型：按「同类输入的处理方式」分类，而不是按物理硬件。</summary>
    public enum DeviceType
    {
        /// <summary>键盘（PC/Web）。</summary>
        Keyboard,

        /// <summary>鼠标（PC/Web）。</summary>
        Mouse,

        /// <summary>手柄（PC）。</summary>
        Gamepad,

        /// <summary>触屏（Android/Web 移动端）。</summary>
        Touch,
    }

    /// <summary>
    /// 设备契约（引擎无关）：玩法只认语义动作，具体硬件差异由实现吞掉。
    /// 实现方（适配层）负责把引擎输入源翻译成 <see cref="PlayerDevice"/> 的动作状态。
    /// </summary>
    public interface IDevice
    {
        /// <summary>设备类型。</summary>
        DeviceType Type { get; }

        /// <summary>是否可用（未插手柄/无触屏时为 false；玩法应据此禁用入口而不是静默兜底）。</summary>
        bool Connected { get; }
    }
}
