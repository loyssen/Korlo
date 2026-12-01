using System;
using System.Collections.Generic;
using System.IO;
using Korlo.Core;
using UnityEngine;

namespace Korlo.Unity
{
    /// <summary>
    /// 架构装配入口（组合根）。场景中挂一个，负责把 Unity 世界接到 Korlo 核心上：
    /// <list type="number">
    /// <item>创建 <see cref="Korlo.Core.Architecture"/> 实例并挂全局访问点 <see cref="Korlo.Core.Architecture.Interface"/>；</item>
    /// <item>注册 <see cref="UtilityTypes"/> 声明的工具（<see cref="GameParams"/> 由本类统一接管）；</item>
    /// <item>装载 GameParams JSON（Inspector 的 TextAsset / 文件路径 / 代码覆写三选一）；</item>
    /// <item>执行 <see cref="ConfigureUtilities"/>（工具就绪后的资源配置钩子）；</item>
    /// <item>按 Inspector 列表顺序注册显式声明的模块；</item>
    /// <item>执行 <see cref="ConfigureArchitecture"/>（游戏代码里直注册 Data / System 的入口——数据先行靠这一步）；</item>
    /// <item><see cref="IArchitecture.Initialize"/>，随后回调 <see cref="OnAssembled"/>。</item>
    /// </list>
    /// 这也正是核心注释要求的装配顺序（Utility → ConfigureUtilities → 模块 → Initialize）。
    /// <para>
    /// 为什么不是「运行期反射扫全场景」：扫全场景无法表达注册顺序、会把未启用的对象也算进来，
    /// 而且出错时只留下难以定位的运行时异常。这里的做法是「Inspector 显式声明 + 编辑器期校验」
    /// （见 <c>Editor/KorloAssemblyValidator.cs</c>）：装配顺序 = 列表顺序，写法即事实。
    /// </para>
    /// <para>
    /// 销毁时（<see cref="OnDestroy"/> 或 <see cref="OnApplicationQuit"/>）执行 <see cref="IArchitecture.Deinit"/>
    /// 并清空全局访问点——核心不做懒创建，未接线即为 null，接线错误会立刻炸出来而不是静默兜底。
    /// </para>
    /// <para>
    /// 场景里出现第二个装配入口是装配错误（编辑期工具会提示）；运行期检测到已装配时本组件自我停用，
    /// 不覆盖先到者，避免两套架构暗中并存。
    /// </para>
    /// </summary>
    /// <remarks>
    /// 未在 Unity Editor 内运行验证（本机没有可远程使用的 Editor 会话）。
    /// API 与语法由离线门禁 <c>ci~/Korlo.Unity.Compile</c> 对着本机 Unity 2022.3 的真实程序集编译确认；
    /// 运行时行为（Awake/OnDestroy 时序、序列化拖拽、Play 模式）仍需在 Editor 内人工验证一次。
    /// </remarks>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(BootstrapExecutionOrder)]
    public class ArchitectureBootstrap : MonoBehaviour
    {
        /// <summary>
        /// 脚本执行顺序（越小越早）。为什么需要：装配必须在其它脚本的 <c>Awake</c>/<c>Start</c>
        /// 取用模块之前完成，否则那些脚本会撞上 <c>Architecture.Interface == null</c>。
        /// 注意：Unity 未承诺销毁顺序同为逆序，因此销毁路径上的取用仍须自行判空（见 <see cref="ControllerNode"/>）。
        /// </summary>
        public const int BootstrapExecutionOrder = -10000;

        /// <summary>
        /// GameParams JSON 的代码注入点（优先级高于 Inspector 配置）。为什么留静态口：
        /// 打包后参数来自远端/自定义容器、或测试要给固定参数时，改动装配代码不如注入数据源。
        /// 注意静态状态在 Enter Play Mode Options 关闭域重载时会跨次运行保留——用完自己置 null。
        /// </summary>
        public static Func<string>? GameParamsJsonProvider { get; set; }

        [Tooltip("显式声明的模块，按列表顺序注册（顺序 = 模块初始化顺序与 Deinit 逆序）。留空表示纯代码装配。")]
        [SerializeField]
        private ModuleNode[] _modules = Array.Empty<ModuleNode>();

        [Tooltip("GameParams 的 JSON 数组（Name/Type/Value）。推荐用 TextAsset：它在各平台（含 Android 打包）都能直接读。")]
        [SerializeField]
        private TextAsset? _gameParamsJson = null;

        [Tooltip("GameParams JSON 的文件路径（相对路径以 StreamingAssets 为基准）。Android 上 StreamingAssets 在 APK 内，请改用上面的 TextAsset。")]
        [SerializeField]
        private string _gameParamsFilePath = string.Empty;

        [Tooltip("接管 KorloLog 到 Unity 控制台。只有特殊调试需要关掉。")]
        [SerializeField]
        private bool _takeOverKorloLog = true;

        [Tooltip("是否加载 Rust 算法库（Korlo.Core.NativeAlgorithms）。默认不加载——显式选择；未加载时调用算法会抛核心的清晰异常。")]
        [SerializeField]
        private bool _loadNativeAlgorithms = false;

        [Tooltip("原生库路径；留空则按平台在常见插件/StreamingAssets 目录里探测（见 NativeLoader.ResolveDefaultLibraryPath）。")]
        [SerializeField]
        private string _nativeLibraryPath = string.Empty;

        private IArchitecture? _architecture;

        /// <summary>本入口持有的架构实例（装配完成后可用）。</summary>
        public IArchitecture? Instance => _architecture;

        /// <summary>是否已完成装配（Awake 成功走过一遍）。</summary>
        public bool IsAssembled => _architecture != null;

        /// <summary>
        /// 是否把架构挂到全局访问点 <see cref="Korlo.Core.Architecture.Interface"/>。
        /// 默认 true（游戏常态）；置 false 用于同场景存在多套架构的场合（工具、自动化测试）。
        /// </summary>
        protected virtual bool ExposeAsGlobalInterface => true;

        /// <summary>
        /// 游戏声明的工具类型，启动时由核心反射构造（要求非抽象闭合类 + public 无参构造）。
        /// <see cref="GameParams"/> 不必写在这里——本类会按 JSON 源单独装配它。
        /// </summary>
        protected virtual Type[] UtilityTypes => Type.EmptyTypes;

        /// <summary>全部工具注册后的配置钩子（此时 GameParams 已装载，可安全读取；先于模块注册与 Initialize）。</summary>
        protected virtual void ConfigureUtilities(IArchitecture architecture)
        {
        }

        /// <summary>
        /// 场景模块注册之后的代码装配钩子，用于直注册 Data / System（数据先行的正规位置）。
        /// 为什么要单独一个钩子：模块的 OnInit 发生在 Initialize 过程中的模块阶段，
        /// 在那里注册 Data 就晚了——核心的编排是「Data → System → Module」，数据必须在这个钩子里先就位。
        /// </summary>
        protected virtual void ConfigureArchitecture(IArchitecture architecture)
        {
        }

        /// <summary>Initialize 完成后的钩子（一次性的启动动作，如打开常驻视图）。</summary>
        protected virtual void OnAssembled(IArchitecture architecture)
        {
        }

        /// <summary>
        /// 解析 GameParams 的 JSON 文本；返回 null 表示本次不装配 <see cref="GameParams"/>。
        /// 覆写本方法即可接入任意来源（Addressables、远端配置、打包期注入），
        /// 例如 <c>return MyConfigService.Load("game_params");</c>。
        /// </summary>
        /// <exception cref="FileNotFoundException">配置了文件路径但文件不存在——静默跳过会让参数表在运行期才报错。</exception>
        protected virtual string? LoadGameParamsJson()
        {
            if (GameParamsJsonProvider != null) return GameParamsJsonProvider();
            if (_gameParamsJson != null) return _gameParamsJson.text;
            if (string.IsNullOrWhiteSpace(_gameParamsFilePath)) return null;

            var path = ResolveGameParamsFilePath(_gameParamsFilePath);
            if (!File.Exists(path))
                throw new FileNotFoundException($"GameParams JSON 文件不存在：{path}", path);
            return File.ReadAllText(path);
        }

        /// <summary>把相对路径按 StreamingAssets 解析；绝对路径原样返回。</summary>
        protected static string ResolveGameParamsFilePath(string pathOrRelative)
        {
            if (Path.IsPathRooted(pathOrRelative)) return pathOrRelative;
            return Path.Combine(Application.streamingAssetsPath, pathOrRelative);
        }

        private void Awake()
        {
            if (_architecture != null) return; // 幂等：Awake 只装配一次

            if (ExposeAsGlobalInterface && Korlo.Core.Architecture.Interface != null)
            {
                KorloLog.Error(
                    "[ArchitectureBootstrap] 架构已经装配（Architecture.Interface 非空）——场景里存在重复装配入口，"
                    + "本组件已停用以免两套架构暗中并存；请只保留一个 ArchitectureBootstrap。");
                enabled = false;
                return;
            }

            if (_takeOverKorloLog) UnityLog.TakeOver();

            var architecture = new Architecture();
            _architecture = architecture;
            if (ExposeAsGlobalInterface) Korlo.Core.Architecture.Interface = architecture;

            try
            {
                LoadNativeLibraryIfRequested();
                architecture.RegisterUtilities(BuildUtilityTypes());
                AssembleGameParams(architecture);
                ConfigureUtilities(architecture);
                RegisterDeclaredModules(architecture);
                ConfigureArchitecture(architecture);
            }
            catch (Exception error)
            {
                // 半装配的架构比明确失败更难查：回滚到「没有架构」的状态再抛出（Deinit 会清掉全局访问点）
                KorloLog.Error($"[ArchitectureBootstrap] 装配失败，已回滚：{error.Message}");
                _architecture = null;
                try
                {
                    architecture.Deinit();
                }
                catch (Exception rollbackError)
                {
                    // 回滚本身出错不能掩盖真正的装配错误，只报告
                    KorloLog.Error($"[ArchitectureBootstrap] 回滚时 Deinit 也抛出异常：{rollbackError}");
                    if (ReferenceEquals(Korlo.Core.Architecture.Interface, architecture))
                        Korlo.Core.Architecture.Interface = null;
                }

                throw;
            }

            architecture.Initialize();
            OnAssembled(architecture);
        }

        private void OnDestroy() => Shutdown();

        private void OnApplicationQuit() => Shutdown();

        /// <summary>
        /// 反初始化。为什么要两个回调都挂：退出播放时 Unity 不保证场景对象一定走 OnDestroy
        /// （编辑器里停止播放尤其如此），OnApplicationQuit 提供确定的反初始化点；Shutdown 幂等，两者都调也只会执行一次。
        /// </summary>
        private void Shutdown()
        {
            var architecture = _architecture;
            if (architecture == null) return;
            _architecture = null;

            try
            {
                architecture.Deinit(); // 核心的 Deinit 自身负责清除指向它的全局访问点
            }
            catch (Exception error)
            {
                KorloLog.Error($"[ArchitectureBootstrap] Deinit 抛出异常，已强制清空架构访问点：{error}");
                if (ReferenceEquals(Korlo.Core.Architecture.Interface, architecture))
                    Korlo.Core.Architecture.Interface = null;
            }
        }

        /// <summary>
        /// 组装 Utility 类型清单：把 <see cref="GameParams"/> 从声明里摘掉，交给 <see cref="AssembleGameParams"/>
        /// 统一装配。为什么：GameParams 需要先装载 JSON 才能注册，走两条路会在容器里撞键。
        /// </summary>
        private Type[] BuildUtilityTypes()
        {
            var declared = UtilityTypes ?? Type.EmptyTypes;
            var result = new List<Type>(declared.Length);
            foreach (var type in declared)
            {
                if (type == typeof(GameParams)) continue;
                result.Add(type);
            }

            return result.ToArray();
        }

        /// <summary>按 JSON 源装配 GameParams。没给 JSON 源就不注册（不用参数表的游戏零负担）。</summary>
        private void AssembleGameParams(IArchitecture architecture)
        {
            var json = LoadGameParamsJson();
            if (json == null)
            {
                foreach (var type in UtilityTypes ?? Type.EmptyTypes)
                {
                    if (type != typeof(GameParams)) continue;
                    throw new InvalidOperationException(
                        "[ArchitectureBootstrap] UtilityTypes 声明了 GameParams，但没有可用的 JSON 源"
                        + "（请在 Inspector 指定 GameParams Json / Game Params File Path，或覆写 LoadGameParamsJson）。");
                }

                return;
            }

            var parameters = new GameParams();
            parameters.LoadJson(json);
            architecture.RegisterUtility(parameters);
            KorloLog.Info($"[ArchitectureBootstrap] GameParams 已装载（{json.Length} 字符）");
        }

        /// <summary>按列表顺序注册显式声明的场景模块，并补注册适配层基类别名。</summary>
        private void RegisterDeclaredModules(IArchitecture architecture)
        {
            if (_modules == null || _modules.Length == 0) return;

            var seen = new HashSet<ModuleNode>();
            foreach (var module in _modules)
            {
                if (module == null)
                    throw new InvalidOperationException(
                        "[ArchitectureBootstrap] 模块列表含空槽位——请在 Inspector 补齐引用或删除该条目（空槽位意味着装配漏了东西）。");
                if (!seen.Add(module))
                    throw new InvalidOperationException(
                        $"[ArchitectureBootstrap] 模块 {module.GetType().Name} 被重复声明，同一个模块实例只能注册一次。");

                architecture.RegisterModule(module.GetType(), module);

                // 基类别名：框架代码按基类型取模块时（GetModule<某适配层基类>()）也能拿到。
                // 只沿适配层基类链走，止于 ModuleNode 本身（多个模块会撞同一个键）。
                for (var baseType = module.GetType().BaseType; baseType != null; baseType = baseType.BaseType)
                {
                    if (baseType == typeof(ModuleNode)) break;
                    if (baseType.Namespace != typeof(ModuleNode).Namespace) break;
                    architecture.RegisterModule(baseType, module);
                }
            }
        }

        /// <summary>
        /// 按 Inspector 开关显式加载原生算法库。失败只告警不阻断启动——
        /// 核心的既定语义是「未加载则调用时抛清晰异常」，这里不做任何兜底实现。
        /// </summary>
        private void LoadNativeLibraryIfRequested()
        {
            if (!_loadNativeAlgorithms) return;
            NativeLoader.TryLoad(string.IsNullOrWhiteSpace(_nativeLibraryPath) ? null : _nativeLibraryPath);
        }
    }
}
