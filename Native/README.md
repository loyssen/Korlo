# Rust 算法层

引擎无关纯计算（P/Invoke 路线），产物 `lib/libkorlo_algorithms.so` 随 commit 提交。

## 算法清单

| 导出 | 签名 | 用途 |
|------|------|------|
| `hit_score` | (fish_x, fish_y, fish_volume, gun_x, gun_y) -> f32 | 目标评分：体积大、距离近者优先（Demo 开火目标选择） |
| `apply_damage` | (hp, damage, crit_rate, crit_multiplier, rng) -> i32 | 伤害公式（hp 制，rng 由调用方传入保证可测） |

## 约定

- `#[no_mangle] extern "C"` 导出；**函数无内部状态、随机数一律由调用方传入**；
- C# 侧绑定：`Framework/KorloCore/Native/NativeAlgorithms.cs`（显式句柄 + GetExport 委托）；
- 装载：适配层 `NativeLoader`（装配根预加载 → `SetLibraryHandle` 注入 Core）。

## 重新构建

```bash
cd Native && nix-shell -p rustc cargo --run 'cargo build --release'
cp target/release/libkorlo_algorithms.so lib/
```
