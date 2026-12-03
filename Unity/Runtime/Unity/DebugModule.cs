using System;
using System.IO;
using Korlo.Core;
using UnityEngine;

namespace Korlo.Unity
{
    /// <summary>
    /// 调试模块组件（对标 KFramework 的 DebugModule）：通道开关 + 文件日志 + 控制台镜像。
    /// <para>文件日志写 <see cref="Application.persistentDataPath"/>（打包后可写；StreamingAssets 打包后只读，不能写那里）。</para>
    /// <para>Editor 里默认关闭（避免污染日常调试输出），由 <see cref="_enableInEditor"/> 显式打开。</para>
    /// </summary>
    public class DebugModule : ModuleHost
    {
        [Tooltip("Editor 里是否也启用（默认关，避免污染日常调试输出）")]
        [SerializeField]
        private bool _enableInEditor;

        [Tooltip("文件日志立即开启")]
        [SerializeField]
        private bool _fileLogOnStart;

        private StreamWriter? _writer;
        private bool _mirrorEngineLog;

        /// <summary>调试逻辑核（通道/等级/输出目标）。</summary>
        public DebugModuleCore Core { get; } = new();

        /// <summary>文件日志是否在写。</summary>
        public bool FileLogEnabled => _writer != null;

        private bool Active => _enableInEditor || !Application.isEditor;

        protected override void OnInit()
        {
            if (!Active) return;

            if (_fileLogOnStart) StartFileLog();
            base.OnInit();
        }

        /// <summary>
        /// 切换文件日志开关。按键绑定留给游戏层（项目用 Input System，框架不碰具体输入后端）。
        /// </summary>
        public void ToggleFileLog()
        {
            if (FileLogEnabled) StopFileLog();
            else StartFileLog();
        }

        /// <summary>开始写文件日志（路径打在控制台，便于排查）。</summary>
        public void StartFileLog()
        {
            if (_writer != null) return;

            var path = Path.Combine(
                Application.persistentDataPath,
                $"debug_{DateTime.Now:yyyyMMdd_HHmmss}.log");
            _writer = new StreamWriter(path, append: false) { AutoFlush = true };
            Core.Sink = WriteToSinks;
            _mirrorEngineLog = true;
            Application.logMessageReceived += OnEngineLog;
            Debug.Log($"[DebugModule] 文件日志已开启：{path}", this);
        }

        /// <summary>停止文件日志并关闭句柄。</summary>
        public void StopFileLog()
        {
            if (_writer == null) return;

            Application.logMessageReceived -= OnEngineLog;
            _mirrorEngineLog = false;
            _writer.Flush();
            _writer.Dispose();
            _writer = null;
            Core.Sink = null;
            Debug.Log("[DebugModule] 文件日志已关闭", this);
        }

        private void OnEngineLog(string condition, string stackTrace, LogType type)
        {
            if (_writer == null) return;
            var level = type == LogType.Error || type == LogType.Exception
                ? DebugLevel.Error
                : type == LogType.Warning ? DebugLevel.Warning : DebugLevel.Info;
            _writer.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}][{level}][engine] {condition}");
            if (level == DebugLevel.Error && !string.IsNullOrEmpty(stackTrace))
                _writer.WriteLine(stackTrace);
        }

        private void WriteToSinks(DebugLevel level, string channel, string message)
        {
            _writer?.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}][{level}][{channel}] {message}");
            if (!_mirrorEngineLog) return;

            switch (level)
            {
                case DebugLevel.Error:
                    Debug.LogError($"[{channel}] {message}", this);
                    break;
                case DebugLevel.Warning:
                    Debug.LogWarning($"[{channel}] {message}", this);
                    break;
                default:
                    Debug.Log($"[{channel}] {message}", this);
                    break;
            }
        }

        protected override void OnDeinit()
        {
            StopFileLog();
            base.OnDeinit();
        }

        private void OnDestroy()
        {
            if (_writer == null) return;
            Application.logMessageReceived -= OnEngineLog;
            _writer.Dispose();
            _writer = null;
        }
    }
}
