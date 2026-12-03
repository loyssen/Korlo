using System;
using Korlo.Core;
using UnityEngine;

namespace Korlo.UnityGame
{
    /// <summary>
    /// 核心日志出口到 Unity 控制台的桥接（组合根职责，对应 Godot 侧把 KorloLog 接管为 GD.Print）。
    /// 为什么由适配层做：核心不认识引擎，日志出口是可替换的静态 Sink；
    /// 不接管的话框架日志只会进 Console 输出（Play 模式里看不到，等于没日志）。
    /// </summary>
    public static class UnityLog
    {
        private static Action<string>? _previousInfoSink;
        private static Action<string>? _previousWarningSink;
        private static Action<string>? _previousErrorSink;

        /// <summary>是否已接管（重复接管会被忽略，避免把 Unity 自身的 Sink 存成「上一层」）。</summary>
        public static bool IsTakenOver { get; private set; }

        /// <summary>接管核心日志到 <see cref="Debug.Log"/> / <see cref="Debug.LogWarning"/> / <see cref="Debug.LogError"/>（幂等）。</summary>
        public static void TakeOver()
        {
            if (IsTakenOver) return;

            _previousInfoSink = KorloLog.InfoSink;
            _previousWarningSink = KorloLog.WarningSink;
            _previousErrorSink = KorloLog.ErrorSink;

            KorloLog.InfoSink = message => Debug.Log(message);
            KorloLog.WarningSink = message => Debug.LogWarning(message);
            KorloLog.ErrorSink = message => Debug.LogError(message);

            IsTakenOver = true;
        }

        /// <summary>
        /// 还原接管前的 Sink。用于测试清理或需要把核心日志接去别处（如文件）的场合；
        /// 装配入口正常关闭时不需要调用——静态状态随编辑器域重载复位。
        /// </summary>
        public static void Release()
        {
            if (!IsTakenOver) return;

            KorloLog.InfoSink = _previousInfoSink ?? (message => Console.WriteLine($"[Korlo:Info] {message}"));
            KorloLog.WarningSink = _previousWarningSink ?? (message => Console.WriteLine($"[Korlo:Warn] {message}"));
            KorloLog.ErrorSink = _previousErrorSink ?? (message => Console.WriteLine($"[Korlo:Error] {message}"));

            _previousInfoSink = null;
            _previousWarningSink = null;
            _previousErrorSink = null;
            IsTakenOver = false;
        }
    }
}
