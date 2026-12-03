using System;
using Korlo.Core;
using UnityEngine;

namespace Korlo.Unity
{
    /// <summary>
    /// 设备模块组件（对应核心 <see cref="DeviceModuleBase"/>，即 KFramework 的 DeviceModule）。
    /// 场景里挂实现 <see cref="IDevice"/> 的组件（键鼠/触屏/手柄各自一个），
    /// 模块初始化时按类型登记；每帧推进玩家设备的动作状态。
    /// <para>框架不绑定具体输入后端（Input System / 原生触摸都不依赖）：
    /// 设备实现由游戏层提供，框架只保证「语义动作」这一层稳定。</para>
    /// </summary>
    public class DeviceModule : ModuleNode
    {
        [Tooltip("实现 IDevice 的组件（键鼠/触屏/手柄），按类型登记")]
        [SerializeField]
        private MonoBehaviour[] _devices = Array.Empty<MonoBehaviour>();

        /// <summary>设备编排逻辑核。</summary>
        public DeviceModuleCore Devices { get; } = new();

        /// <summary>取玩家设备包装器（动作名 → 三态/轴值）。</summary>
        public PlayerDevice Player(string playerId = "p1") => Devices.Player(playerId);

        protected override void OnInit()
        {
            for (var i = 0; i < _devices.Length; i++)
            {
                if (_devices[i] is IDevice device)
                {
                    Devices.Register(device);
                    continue;
                }

                throw new InvalidOperationException(
                    $"[{GetType().Name}] 第 {i + 1} 个设备槽位没有实现 IDevice——检查 Inspector 引用。");
            }

            foreach (var missing in Devices.MissingDevices)
                Debug.LogWarning($"[{GetType().Name}] 声明的设备 {missing} 尚未接入，相关入口应禁用。", this);

            base.OnInit();
        }

        private void Update() => Devices.Tick(Time.deltaTime);

        protected override void OnDeinit()
        {
            Devices.Clear();
            base.OnDeinit();
        }
    }
}
