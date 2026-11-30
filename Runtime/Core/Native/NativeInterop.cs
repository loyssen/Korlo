using System;
using System.Runtime.InteropServices;

namespace Korlo.Core
{
    /// <summary>
    /// 原生库加载与符号解析。
    ///
    /// 为什么不用 <c>System.Runtime.InteropServices.NativeLibrary</c>：它是 .NET Core 3.0+ 的类型，
    /// 不属于 .NET Standard 2.1，Unity（Mono/IL2CPP）里并不存在。这里用最小 P/Invoke 覆盖
    /// Windows / Linux / macOS 三平台，使核心在 Unity 与 .NET 下行为一致——
    /// 契合上游「Core 只认句柄、路径与加载策略由适配层决定」的设计。
    ///
    /// 仅实现适配层真正需要的两件事：按路径加载、按名字取导出符号。
    /// 库本身由适配层决定放在哪里（Unity 侧建议放 <c>Runtime/Plugins/&lt;平台&gt;/</c>）。
    /// </summary>
    internal static class NativeInterop
    {
        private const int RtldLazy = 0x00001;

        // Linux/glibc 的 dlopen 在不同发行版里可能来自 libdl.so.2、libdl.so 或已并入 libc，
        // 逐个尝试（Mono/IL2CPP 下同样适用）。
        [DllImport("libdl.so.2", EntryPoint = "dlopen")] private static extern IntPtr DlopenGlibc(string fileName, int flags);
        [DllImport("libdl.so", EntryPoint = "dlopen")] private static extern IntPtr DlopenLibdl(string fileName, int flags);
        [DllImport("libc", EntryPoint = "dlopen")] private static extern IntPtr DlopenLibc(string fileName, int flags);
        [DllImport("libdl.so.2", EntryPoint = "dlsym")] private static extern IntPtr DlsymGlibc(IntPtr handle, string symbol);
        [DllImport("libdl.so", EntryPoint = "dlsym")] private static extern IntPtr DlsymLibdl(IntPtr handle, string symbol);
        [DllImport("libc", EntryPoint = "dlsym")] private static extern IntPtr DlsymLibc(IntPtr handle, string symbol);

        // macOS：dlopen/dlsym 在 libSystem 中（libdl.dylib 通常是指向它的兼容层）。
        [DllImport("libdl.dylib", EntryPoint = "dlopen")] private static extern IntPtr DlopenMac(string fileName, int flags);
        [DllImport("libdl.dylib", EntryPoint = "dlsym")] private static extern IntPtr DlsymMac(IntPtr handle, string symbol);

        // Windows
        [DllImport("kernel32", EntryPoint = "LoadLibraryW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryWindows(string fileName);
        [DllImport("kernel32", EntryPoint = "GetProcAddress", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddressWindows(IntPtr handle, string symbol);

        /// <summary>当前是否 Windows 平台（运行期判定，不依赖引擎宏）。</summary>
        internal static bool IsWindows => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

        /// <summary>当前是否 macOS。</summary>
        internal static bool IsMacOS => RuntimeInformation.IsOSPlatform(OSPlatform.OSX);

        /// <summary>加载原生库并返回句柄；失败抛 <see cref="DllNotFoundException"/>（含路径，便于定位）。</summary>
        internal static IntPtr Load(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("原生库路径不能为空。", nameof(path));
            IntPtr handle;
            if (IsWindows)
            {
                handle = LoadLibraryWindows(path);
            }
            else if (IsMacOS)
            {
                handle = DlopenMac(path, RtldLazy);
            }
            else
            {
                handle = DlopenGlibc(path, RtldLazy);
                if (handle == IntPtr.Zero) handle = DlopenLibdl(path, RtldLazy);
                if (handle == IntPtr.Zero) handle = DlopenLibc(path, RtldLazy);
            }
            if (handle == IntPtr.Zero) throw new DllNotFoundException($"无法加载原生库：{path}");
            return handle;
        }

        /// <summary>已加载库中解析导出符号；未找到抛 <see cref="EntryPointNotFoundException"/>。</summary>
        internal static IntPtr GetExport(IntPtr handle, string symbol)
        {
            if (handle == IntPtr.Zero) throw new ArgumentException("原生库句柄为空，请先注入已加载的句柄。", nameof(handle));
            if (string.IsNullOrEmpty(symbol)) throw new ArgumentException("符号名不能为空。", nameof(symbol));
            IntPtr address;
            if (IsWindows)
            {
                address = GetProcAddressWindows(handle, symbol);
            }
            else if (IsMacOS)
            {
                address = DlsymMac(handle, symbol);
            }
            else
            {
                address = DlsymGlibc(handle, symbol);
                if (address == IntPtr.Zero) address = DlsymLibdl(handle, symbol);
                if (address == IntPtr.Zero) address = DlsymLibc(handle, symbol);
            }
            if (address == IntPtr.Zero) throw new EntryPointNotFoundException($"原生库中找不到符号：{symbol}");
            return address;
        }
    }
}
