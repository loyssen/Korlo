using System.Runtime.InteropServices;
using System;

namespace Korlo.Core
{

    /// <summary>
    /// Rust 算法层绑定（Native/libkorlo_algorithms）。
    /// 适配层启动时显式加载并把句柄经 <see cref="SetLibraryHandle"/> 注入（Core 无路径知识，
    /// 显式句柄彻底绕开 DllImport 名字探测）；未注入时调用抛清晰异常。
    /// 算法约定：无内部状态、随机数由调用方传入（FFI 边界可测）。
    /// 重新构建：仓库根 <c>cd Native && nix-shell -p rustc cargo --run 'cargo build --release'</c>
    /// → 产物拷 <c>Native/lib/</c>（随 commit 提交）。
    /// </summary>
    public static class NativeAlgorithms
    {
        /// <summary>库是否已注入可用。</summary>
        public static bool IsAvailable => _handle != IntPtr.Zero;

        /// <summary>注入已加载的库句柄（适配层 NativeLoader 调用；解析导出并缓存委托）。</summary>
        public static void SetLibraryHandle(IntPtr handle)
        {
            _handle = handle;
            _hitScore = Marshal.GetDelegateForFunctionPointer<HitScoreFn>(
                NativeInterop.GetExport(handle, "hit_score"));
            _applyDamage = Marshal.GetDelegateForFunctionPointer<ApplyDamageFn>(
                NativeInterop.GetExport(handle, "apply_damage"));
        }

        /// <summary>目标评分：体积大、距离近者优先（选最高分者为开火目标）。</summary>
        public static float HitScore(float fishX, float fishY, float fishVolume, float gunX, float gunY)
        {
            EnsureAvailable();
            return _hitScore!(fishX, fishY, fishVolume, gunX, gunY);
        }

        /// <summary>伤害计算（hp 制）：rng ∈ [0,1) 由调用方传入；返回剩余 hp（不低于 0）。</summary>
        public static int ApplyDamage(int hp, int damage, float critRate, float critMultiplier, float rng)
        {
            EnsureAvailable();
            return _applyDamage!(hp, damage, critRate, critMultiplier, rng);
        }

        private static IntPtr _handle;
        private static HitScoreFn? _hitScore;
        private static ApplyDamageFn? _applyDamage;

        private static void EnsureAvailable()
        {
            if (!IsAvailable)
                throw new InvalidOperationException(
                    "[NativeAlgorithms] libkorlo_algorithms 未注入——适配层启动时应经 NativeLoader 加载并 SetLibraryHandle" +
                    "（库文件 Native/lib/libkorlo_algorithms.so，缺失时重新构建 Rust 层）。");
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate float HitScoreFn(float fishX, float fishY, float fishVolume, float gunX, float gunY);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int ApplyDamageFn(int hp, int damage, float critRate, float critMultiplier, float rng);
    }
}
