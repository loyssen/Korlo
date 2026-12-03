using System;
using System.Collections.Generic;
using System.Linq;
namespace Korlo.Core
{

    /// <summary>
    /// 设备模块逻辑核（对标 KFramework 的 DeviceModule）：按 <see cref="DeviceType"/> 汇总需求、
    /// 持有已创建设备、把缺设备的事实暴露给上层（不静默兜底）。
    /// 具体硬件在适配层实现 <see cref="IDevice"/> 并注册进来。
    /// </summary>
    public class DeviceModuleCore
    {
        private readonly Dictionary<DeviceType, IDevice> _devices = new();
        private readonly Dictionary<string, PlayerDevice> _players = new(StringComparer.Ordinal);
        private readonly HashSet<DeviceType> _required = new();

        /// <summary>声明一类设备需求（由输入系统在初始化时登记）。</summary>
        public void Require(DeviceType type) => _required.Add(type);

        /// <summary>登记一台设备（同类型覆盖并告警）。</summary>
        public void Register(IDevice device)
        {
            if (device == null) throw new ArgumentNullException(nameof(device));
            if (_devices.ContainsKey(device.Type))
                KorloLog.Warning($"[DeviceModule] 设备类型 {device.Type} 已注册，将被覆盖");
            _devices[device.Type] = device;
        }

        /// <summary>已声明但尚未接入的设备类型（输入系统据此禁用入口并提示）。</summary>
        public IEnumerable<DeviceType> MissingDevices => _required.Where(type => !_devices.ContainsKey(type));

        /// <summary>取设备（未注册返回 null——调用方须自行处理缺失，不做默认值兜底）。</summary>
        public IDevice? Get(DeviceType type) => _devices.TryGetValue(type, out var device) ? device : null;

        /// <summary>取玩家设备包装器（首次访问创建）。</summary>
        public PlayerDevice Player(string playerId = "p1")
        {
            if (playerId == null) throw new ArgumentNullException(nameof(playerId));
            if (_players.TryGetValue(playerId, out var device)) return device;
            device = new PlayerDevice();
            _players[playerId] = device;
            return device;
        }

        /// <summary>推进所有玩家设备的单帧状态。</summary>
        public void Tick(float deltaTime)
        {
            foreach (var device in _players.Values)
                device.Tick(deltaTime);
        }

        /// <summary>清空全部注册与玩家状态（切场景时用）。</summary>
        public void Clear()
        {
            _devices.Clear();
            _players.Clear();
            _required.Clear();
        }
    }
}
