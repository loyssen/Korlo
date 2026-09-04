# Rust 算法层

高性能游戏算法，编译为 Unity 可调用的原生 DLL。

## 构建

```bash
cd Algorithms
cargo build --release
```

- 产物：`target/release/algorithms.dll` → 手动拷贝到 `Assets/Plugins/`
- C# 绑定：构建时自动生成到 `Assets/Scripts/Generated/RustBindings.cs`

## 约定

- 算法函数加 `#[csbindgen]` 注解 → C# 绑定自动生成
- 数据读取：`serde_json` 直接读 `GameData/Export/*.json`
- 不写 Unity API（纯计算，与引擎解耦）
