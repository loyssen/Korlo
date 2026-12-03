namespace Korlo.Core
{

    /// <summary>
    /// 设备模块基类（纯 C# 形态）——设备注册与玩家动作层，对标 KFramework 的 DeviceModule。
    /// 逻辑在 <see cref="DeviceModuleCore"/>；本类只提供模块宿主与按帧推进入口。
    /// 平台差异（键鼠/触屏/手柄）由适配层实现 <see cref="IDevice"/> 后注入，Core 不判断平台。
    /// </summary>
    public abstract class DeviceModuleBase : ModuleBase
    {
        /// <summary>设备编排逻辑核。</summary>
        public DeviceModuleCore Devices { get; } = new();

        /// <summary>推进所有玩家设备的单帧状态（适配层在 Update 里调用）。</summary>
        public void Tick(float deltaTime) => Devices.Tick(deltaTime);

        protected override void OnDeinit()
        {
            Devices.Clear();
            base.OnDeinit();
        }
    }
}
