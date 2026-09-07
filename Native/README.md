# Rust 算法层

高性能玩法算法，引擎无关纯计算（供 Gameplay 模块的玩法系统调用）。**待接入**。

## 规划

- 接入形态二选一：C# P/Invoke 调原生动态库（保持现有 cdylib + csbindgen 路线），
  或 Godot GDExtension——接入时定案并在框架设计文档登记；
- 算法函数加 `#[csbindgen]` 注解 → C# 绑定自动生成；
- 数据读取：`serde_json` 直接读 `GameData/*.json`；
- 不写引擎 API（纯计算，与引擎解耦）。
