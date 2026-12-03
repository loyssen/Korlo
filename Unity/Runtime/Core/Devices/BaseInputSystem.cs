namespace Korlo.Core
{

    /// <summary>
    /// 输入系统基类（对应 KFramework 的 BaseInputSystem&lt;TDevice&gt;）：
    /// 声明本系统需要的设备类型，并在初始化时向设备模块登记需求。
    /// 设备创建（Prefab/硬件句柄/InputAction 绑定）留在适配层——Core 不碰引擎输入 API。
    /// </summary>
    public abstract class BaseInputSystem<TDevice> : AbstractSystem where TDevice : class, IDevice
    {
        /// <summary>本系统消费的设备类型。</summary>
        public abstract DeviceType DeviceType { get; }

        /// <summary>设备模块（缺失即抛清晰异常，不做静默兜底）。</summary>
        protected DeviceModuleBase Devices =>
            this.GetModule<DeviceModuleBase>();

        /// <summary>本系统可用的设备实例（未接入返回 null，调用方须禁用入口）。</summary>
        protected TDevice? Device => Devices.Devices.Get(DeviceType) as TDevice;

        protected override void OnInit()
        {
            Devices.Devices.Require(DeviceType);
            OnInit(Device);
        }

        /// <summary>设备就绪后的初始化（设备可能为 null——按需求禁用入口）。</summary>
        protected abstract void OnInit(TDevice? device);
    }
}
