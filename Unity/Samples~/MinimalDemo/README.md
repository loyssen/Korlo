# MinimalDemo —— 最小可运行示例（三步搭出场景）

这个示例只做一件事：**按钮 → 命令 → 数据 → 绑定属性 + 事件 → 显示与系统日志**，
把 Korlo 的分层装配完整走通一遍。示例根目录没有 `.unity` 场景文件（本包在无 Editor 的环境里开发，
手写场景文件等于伪造资产），所以场景按下面三步在 Editor 里搭——大约 3 分钟。

| 文件 | 角色 |
|------|------|
| `Scripts/DemoBootstrap.cs` | 装配入口：直注册数据层 `CounterData` |
| `Scripts/CounterModule.cs` | 模块：收集子级系统（列表在 Inspector） |
| `Scripts/CounterSystem.cs` | 系统：订阅计数事件、接入逐帧分发（`IUpdate`） |
| `Scripts/CounterData.cs` | 数据：`BindableProperty<int> Count` + 上限（来自 GameParams） |
| `Scripts/IncrementCountCommand.cs` | 命令：改状态 + 发事件 |
| `Scripts/CounterChangedEvent.cs` | 事件：值类型，零分配 |
| `Scripts/CounterView.cs` | 表现层：显示计数、按钮点击翻译成命令 |
| `GameParams.json` | 参数表（`TitleText` / `MaxCount`） |

## 前提

- Unity 2022.3 LTS。
- 项目 `Packages/manifest.json` 里有本包（见仓库 `ProjectTemplate~/` 的模板，或直接 `file:` 指向本仓库）。
- 示例脚本来自 Package Manager 的 **Korlo → Samples → Import**（落到 `Assets/Samples/...`），
  或手动把 `Samples~/MinimalDemo/` 拷进 `Assets/`。示例自带 asmdef（引用 `Korlo.Core`、`Korlo.Unity`、`UnityEngine.UI`），
  手动拷贝时不要把 asmdef 弄丢，否则脚本会掉进 `Assembly-CSharp` 而引用不到包的程序集。

## 第 1 步：生成装配骨架

菜单 **Tools/Korlo/创建装配骨架**，得到：

```
Korlo                        (ArchitectureBootstrap)
├─ UpdateDispatcher          (UpdateDispatcher)
└─ Modules
   └─ DemoModule             (ModuleHost)
      └─ DemoSystem          (SystemBase)
```

这一步是纯便利：骨架就是「一个装配入口 + 一个逐帧分发组件 + 一个模块 + 一个系统」的层级，
工具顺手把引用关系写进了序列化字段。不想用工具就手搭同样结构。

## 第 2 步：换成示例脚本并接线

1. `Korlo` 上的 `ArchitectureBootstrap` → **Replace Component** 换成 `DemoBootstrap`
   （或保留原组件、禁用掉，另加 `DemoBootstrap`；但**一个场景只能有一个启用的装配入口**，否则运行时报错并自我停用）。
2. `DemoModule` 上的 `ModuleHost` → 换成 `CounterModule`。
3. `DemoSystem` 上的 `SystemBase` → 换成 `CounterSystem`，
   并确认 `CounterModule` 的 **Systems** 列表里仍然是 `CounterSystem`（换组件会断开引用，需要重拖或点列表回收）。
4. 把 `Samples~/MinimalDemo/GameParams.json` 拖到 `DemoBootstrap` 的 **Game Params Json** 槽位。
5. 建 UI：`GameObject → UI → Canvas`，其下加 `UI → Legacy → Text` 和 `UI → Legacy → Button`
   （用旧版 Text 是为了不依赖 TextMeshPro 资源导入）。
6. 在 `Canvas` 上加 `CounterView` 组件，把 Text 与 Button 分别拖到 **Label** / **Button** 槽位。

> 接错了也不用猜：菜单 **Tools/Korlo/校验当前场景装配** 会指出「模块没被收集 / 系统没人认领 /
> 空槽位 / 重复装配入口 / 缺 GameParams 源」等具体问题；进入播放前也会自动体检一次。

## 第 3 步：运行并观察

点播放，Console 里应当按顺序出现：

```
[Korlo:Info] [MinimalDemo] 数据层已注册：CounterData
[Korlo:Info] [MinimalDemo] CounterSystem 就绪：已订阅计数事件，逐帧驱动已注册（CounterSystem）
[Korlo:Info] [MinimalDemo] CounterModule 就绪：子级系统 1 个
[Korlo:Info] [MinimalDemo] 装配完成——点按钮加一，Console 可看到系统侧的事件与逐帧日志。
```

（顺序即核心的初始化编排：Data → 直注册 System → Module 的子级系统 → 模块 OnInit。）

- 点按钮：Text 显示 `Korlo Minimal Demo` + `Count: N / 5`，Console 出现 `计数变为 N`。
- 点满 5 次：计数停止增长，Console 提示已达上限（改 `GameParams.json` 的 `MaxCount` 可调）。
- 停止播放：Console 出现 `CounterSystem 注销（累计运行 x.x 秒）` 与 `CounterModule 注销`——**Deinit 走通**，
  说明场景退出时架构被正确反初始化（`Architecture.Interface` 也已清空）。

## 边界检查清单（改动适配层后照这个跑一遍）

1. 故意删掉 `DemoBootstrap` 的模块列表条目 → 运行时报「模块列表含空槽位」；编辑器校验也会先报出来。
2. 故意放两个 `ArchitectureBootstrap` → 第二个自我停用并报错（不会两套架构并存）。
3. 故意不拖 `GameParams.json` → `DemoBootstrap` 装配失败并说明缺 JSON 源（不是静默空参数表）。
4. 故意删掉 `CounterSystem` 的逐帧注册（注释掉 `this.RegisterTick()`）→ 其余功能照常，只有逐帧日志消失。
5. 故意删掉 `UpdateDispatcher` 对象 → Console 告警「注册更新失败：场景中没有 UpdateDispatcher」。

## 未验证项

本示例脚本经临时 csc 工程（netstandard2.1 / C# 9）对 Unity 2022.3 的 `UnityEngine.CoreModule` 编译通过，
`UnityEngine.UI` 用的是临时 stub；**没有在 Unity Editor 内导入、编译或运行过**。
上面 Console 文案是按代码路径推导的预期输出，首次运行请以实际日志为准。
