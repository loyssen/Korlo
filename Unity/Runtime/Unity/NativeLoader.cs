using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Korlo.Core;
using UnityEngine;

namespace Korlo.UnityGame
{
    /// <summary>
    /// Rust 算法库（<see cref="NativeAlgorithms"/>）的装载器：适配层唯一认识「库放在哪」的地方。
    /// 核心只认句柄（<see cref="NativeInterop.Load"/> / <see cref="NativeInterop.GetExport"/> 是 internal，
    /// 经 <c>InternalsVisibleTo("Korlo.UnityGame")</c> 对适配层可见），路径与加载策略属于引擎知识。
    /// <para>
    /// 设计取向是「显式选择」：是否加载由游戏侧决定（<see cref="ArchitectureBootstrap"/> 的 Inspector 开关，
    /// 或直接调用 <see cref="TryLoad"/> / <see cref="Load"/>）。未加载时调用
    /// <see cref="NativeAlgorithms.HitScore"/> 会抛核心的清晰异常——这是既定语义，
    /// 这里刻意不做托管兜底实现，以免「原生库没加载」被一段纯 C# 近似算法掩盖过去。
    /// </para>
    /// </summary>
    /// <remarks>未在 Unity Editor 内运行验证（见交付说明）：加载路径探测与插件实际落位需要在 Editor/打包后各验一次。</remarks>
    public static class NativeLoader
    {
        /// <summary>库文件名（不含目录）。Windows 的命名规则与 Unix 不同。</summary>
        public const string DefaultLibraryFileName = "korlo_algorithms";

        private static IntPtr _handle;

        /// <summary>原生插件架构子目录候选（Unity 惯例的名字大小写不统一，全部试一遍）。</summary>
        private static readonly string[] ArchitectureFolderCandidates = { "x86_64", "X64", "arm64", "ARM64", "x86" };

        /// <summary>库是否已成功加载并注入核心。</summary>
        public static bool IsLoaded => _handle != IntPtr.Zero;

        /// <summary>已加载的库句柄（未加载为 <see cref="IntPtr.Zero"/>）。</summary>
        public static IntPtr Handle => _handle;

        /// <summary>当前平台下的库文件名（libkorlo_algorithms.so / libkorlo_algorithms.dylib / korlo_algorithms.dll）。</summary>
        public static string PlatformLibraryFileName =>
            RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? DefaultLibraryFileName + ".dll"
                : RuntimeInformation.IsOSPlatform(OSPlatform.OSX)
                    ? "lib" + DefaultLibraryFileName + ".dylib"
                    : "lib" + DefaultLibraryFileName + ".so";

        /// <summary>
        /// 加载指定路径的库并把句柄注入核心（幂等：已加载则直接返回 true）。
        /// 失败时告警并返回 false，不抛异常——适合装配期「有没有都能跑」的用法。
        /// </summary>
        public static bool TryLoad(string? libraryPath)
        {
            if (IsLoaded) return true;

            var path = string.IsNullOrWhiteSpace(libraryPath) ? ResolveDefaultLibraryPath() : libraryPath!;
            if (path == null)
            {
                KorloLog.Warning(
                    $"[NativeLoader] 未找到算法库文件（{PlatformLibraryFileName}）——算法调用将抛清晰异常；"
                    + "把库放到 StreamingAssets 或 Assets/Plugins/<平台>/ 下，或用 bootstrap 的原生库路径字段显式指定。");
                return false;
            }

            try
            {
                Inject(NativeInterop.Load(path!), path!);
                return true;
            }
            catch (Exception error)
            {
                // 不兜底：只报告，调用方（游戏）自己决定降级策略
                KorloLog.Warning($"[NativeLoader] 算法库加载失败（{path}）：{error.Message}");
                return false;
            }
        }

        /// <summary>
        /// 加载指定路径的库，失败直接抛（<see cref="DllNotFoundException"/> / <see cref="EntryPointNotFoundException"/>）。
        /// 适合「算法是玩法必需能力」的场合——缺能力就该在装配期炸，而不是跑起来才发现。
        /// </summary>
        public static void Load(string libraryPath)
        {
            if (IsLoaded) return;
            if (string.IsNullOrWhiteSpace(libraryPath))
                throw new ArgumentException("原生库路径不能为空。", nameof(libraryPath));

            Inject(NativeInterop.Load(libraryPath), libraryPath);
        }

        /// <summary>按平台默认候选路径加载（<see cref="TryLoad"/> 的便捷形态）。</summary>
        public static bool TryLoadDefault() => TryLoad(null);

        /// <summary>
        /// 解析默认库路径：按顺序返回第一个存在的候选文件，都不存在时返回 null。
        /// 候选覆盖「开发期放 StreamingAssets」与「打包放原生插件目录」两种常见落位。
        /// 架构子目录名按 Unity 插件目录惯例多试几个（x86_64 / X64 / arm64 / ARM64 / x86）——
        /// 不同平台的名称大小写不一致，与其去映射平台不如直接探测；这些落位未在真机验证过。
        /// </summary>
        public static string? ResolveDefaultLibraryPath()
        {
            foreach (var candidate in EnumerateDefaultCandidates())
            {
                if (File.Exists(candidate)) return candidate;
            }

            return null;
        }

        private static IEnumerable<string> EnumerateDefaultCandidates()
        {
            var fileName = PlatformLibraryFileName;

            yield return Path.Combine(Application.streamingAssetsPath, "Korlo", fileName);
            yield return Path.Combine(Application.streamingAssetsPath, "korlo", fileName);
            yield return Path.Combine(Application.streamingAssetsPath, fileName);

            foreach (var architectureFolder in ArchitectureFolderCandidates)
            {
                yield return Path.Combine(Application.dataPath, "Plugins", architectureFolder, fileName);
                yield return Path.Combine(Application.dataPath, "Plugins", architectureFolder, "Korlo", fileName);
            }

            yield return Path.Combine(Application.dataPath, "Plugins", fileName);
        }

        private static void Inject(IntPtr handle, string path)
        {
            _handle = handle;
            NativeAlgorithms.SetLibraryHandle(handle);
            KorloLog.Info($"[NativeLoader] 算法库已加载：{path}");
        }
    }
}
