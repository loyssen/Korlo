using System;
namespace Korlo.Core
{

    /// <summary>
    /// 框架级日志出口。Core 无引擎依赖，日志经可替换的静态 Sink 输出
    /// （默认 Console；引擎适配层启动时接管为引擎日志，如 Godot 的 GD.Print）。
    /// </summary>
    public static class KorloLog
    {
        public static Action<string> InfoSink { get; set; } = msg => Console.WriteLine($"[Korlo:Info] {msg}");
        public static Action<string> WarningSink { get; set; } = msg => Console.WriteLine($"[Korlo:Warn] {msg}");
        public static Action<string> ErrorSink { get; set; } = msg => Console.WriteLine($"[Korlo:Error] {msg}");

        public static void Info(string message) => InfoSink(message);

        public static void Warning(string message) => WarningSink(message);

        public static void Error(string message) => ErrorSink(message);
    }
}
