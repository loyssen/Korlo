using System.Runtime.InteropServices;
using Godot;

namespace Korlo.GodotGame;

/// <summary>
/// Rust 算法库装载器：适配层启动时显式预加载（res:// 路径解析属于引擎知识，归适配层；
/// Core 的 DllImport("korlo_algorithms") 经同名句柄复用）。
/// </summary>
public static class NativeLoader
{
    private static IntPtr _handle;

    /// <summary>预加载算法库（幂等）。加载失败告警不阻断启动（算法调用时抛清晰异常）。</summary>
    public static void EnsureLoaded()
    {
        if (_handle != IntPtr.Zero) return;

        var libraryPath = ProjectSettings.GlobalizePath("res://Native/lib/libkorlo_algorithms.so");
        if (NativeLibrary.TryLoad(libraryPath, out var handle))
        {
            _handle = handle;
            Core.NativeAlgorithms.SetLibraryHandle(handle); // 句柄注入（绕开名字探测）
            Core.KorloLog.Info($"[NativeLoader] 算法库已加载：{libraryPath}");
        }
        else
        {
            Core.KorloLog.Warning($"[NativeLoader] 算法库加载失败（{libraryPath}）——算法调用将不可用；" +
                                  "重新构建：cd Native && nix-shell -p rustc cargo --run 'cargo build --release' 并拷贝产物到 Native/lib/");
        }
    }
}
