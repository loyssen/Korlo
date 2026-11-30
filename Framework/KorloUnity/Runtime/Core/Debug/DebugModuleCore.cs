using System;
using System.Collections.Generic;
namespace Korlo.Core
{

    /// <summary>日志等级（过滤用；与引擎日志系统解耦）。</summary>
    public enum DebugLevel
    {
        Info,
        Warning,
        Error,
    }

    /// <summary>
    /// 调试模块逻辑核（对标 KFramework 的 DebugModule）：
    /// 通道开关 + 等级过滤 + 输出目标注入。文件与控制台落在适配层——
    /// Core 只决定「这条日志该不该出、出到哪里」，不碰平台 API。
    /// </summary>
    public class DebugModuleCore
    {
        private readonly Dictionary<string, bool> _channels = new(StringComparer.Ordinal);
        private readonly HashSet<DebugLevel> _levels = new() { DebugLevel.Info, DebugLevel.Warning, DebugLevel.Error };

        /// <summary>输出目标（适配层注入：控制台/文件/网络）。未接时静默丢弃——调试输出不应影响玩法。</summary>
        public Action<DebugLevel, string, string>? Sink { get; set; }

        /// <summary>默认是否放行未登记通道的日志。</summary>
        public bool AllowUnregisteredChannels { get; set; } = true;

        /// <summary>登记/切换通道开关（如 "Device"、"Flow"）。</summary>
        public void SetChannel(string channel, bool enabled)
        {
            if (string.IsNullOrEmpty(channel)) throw new ArgumentException("通道名不能为空。", nameof(channel));
            _channels[channel] = enabled;
        }

        /// <summary>通道是否放行。</summary>
        public bool IsChannelEnabled(string channel)
        {
            if (string.IsNullOrEmpty(channel)) return AllowUnregisteredChannels;
            return _channels.TryGetValue(channel, out var enabled) ? enabled : AllowUnregisteredChannels;
        }

        /// <summary>等级是否放行。</summary>
        public bool IsLevelEnabled(DebugLevel level) => _levels.Contains(level);

        /// <summary>只放行指定等级。</summary>
        public void SetLevels(params DebugLevel[] levels)
        {
            _levels.Clear();
            if (levels == null) return;
            for (var i = 0; i < levels.Length; i++) _levels.Add(levels[i]);
        }

        /// <summary>写一条日志（通道或等级不放行时直接返回）。</summary>
        public void Write(DebugLevel level, string channel, string message)
        {
            if (!IsLevelEnabled(level) || !IsChannelEnabled(channel)) return;
            Sink?.Invoke(level, channel ?? string.Empty, message ?? string.Empty);
        }

        /// <summary>清空通道开关（恢复默认放行）。</summary>
        public void ClearChannels() => _channels.Clear();
    }
}
