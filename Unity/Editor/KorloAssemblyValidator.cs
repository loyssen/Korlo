using System;
using System.Collections.Generic;
using System.Reflection;
using Korlo.Core;
using Korlo.Unity;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Korlo.Editor
{
    /// <summary>
    /// 场景装配校验器：编辑器期把「运行期才会炸」的装配问题提前说出来。
    /// <para>
    /// 为什么值得有这个工具：本适配层刻意不在运行期反射扫全场景（顺序不可控、静默包含未启用对象），
    /// 代价是「声明漏了/多了一份」必须有人看得见——那就是这里。校验只读场景，不改任何东西。
    /// </para>
    /// 校验项：装配入口数量、模块列表空槽位/重复、模块是否被任何入口收集、系统是否被认领/被两个模块抢、
    /// 更新分发组件数量、GameParams 源与 Utility 声明、原生库开关与默认路径探测结果。
    /// </summary>
    internal static class KorloAssemblyValidator
    {
        /// <summary>校验结果（只读报告）。</summary>
        internal sealed class Report
        {
            internal readonly List<string> Errors = new();
            internal readonly List<string> Warnings = new();
            internal readonly List<string> Infos = new();

            internal bool HasErrors => Errors.Count > 0;

            internal string Summary => $"错误 {Errors.Count} · 警告 {Warnings.Count} · 提示 {Infos.Count}";
        }

        /// <summary>校验一个已加载场景（返回的报告由调用方输出）。</summary>
        internal static Report Inspect(Scene scene)
        {
            var report = new Report();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                report.Errors.Add($"场景无效或未加载：'{scene.name}'。请先打开目标场景。");
                return report;
            }

            var bootstraps = SceneQuery.FindComponents<ArchitectureBootstrap>(scene);
            var modules = SceneQuery.FindComponents<ModuleNode>(scene);
            var systems = SceneQuery.FindComponents<SystemNode>(scene);
            var controllers = SceneQuery.FindComponents<ControllerNode>(scene);
            var dispatchers = SceneQuery.FindComponents<UpdateDispatcher>(scene);

            InspectBootstraps(report, bootstraps, modules, dispatchers);
            InspectModuleOrder(report, bootstraps);
            InspectModules(report, bootstraps, modules, systems);
            InspectUpdateDispatchers(report, dispatchers);
            InspectLooseControllers(report, controllers, bootstraps);
            InspectUnpickableLayerComponents(report, scene);

            return report;
        }

        private static void InspectBootstraps(
            Report report,
            ArchitectureBootstrap[] bootstraps,
            ModuleNode[] modules,
            UpdateDispatcher[] dispatchers)
        {
            if (bootstraps.Length == 0)
            {
                report.Errors.Add(
                    "场景里没有 ArchitectureBootstrap——运行期一切 GetModule/GetSystem 都会抛「Architecture.Interface 未赋值」。"
                    + "菜单 Tools/Korlo/创建装配骨架 可以一键补齐。");
                return;
            }

            if (bootstraps.Length > 1)
            {
                report.Errors.Add(
                    $"场景里有 {bootstraps.Length} 个 ArchitectureBootstrap（{Describe(bootstraps)}）——"
                    + "第二个入口会在运行期自我停用并报错；请只保留一个，多套架构需求请用 ExposeAsGlobalInterface=false 明确表达。");
            }

            var collected = new HashSet<ModuleNode>();
            foreach (var bootstrap in bootstraps)
            {
                var declared = SceneQuery.ReadSerializedArray<ModuleNode>(bootstrap, "_modules");
                if (declared == null)
                {
                    report.Errors.Add($"{Describe(bootstrap)} 读不到模块列表字段 _modules——可能是校验工具与适配层代码版本不一致。");
                    continue;
                }

                for (var i = 0; i < declared.Length; i++)
                {
                    var module = declared[i];
                    if (module == null)
                    {
                        report.Errors.Add($"{Describe(bootstrap)} 的模块列表第 {i} 项是空槽位——运行期会直接抛异常，请补齐或删除该条目。");
                        continue;
                    }

                    if (!collected.Add(module))
                    {
                        report.Errors.Add(
                            $"{Describe(module)} 被多个装配入口/多次收集——运行期会撞「已注册」异常，一个模块实例只能注册一次。");
                    }

                    if (!module.gameObject.activeInHierarchy)
                        report.Warnings.Add($"{Describe(module)} 所在对象未启用，但会被照常注册（装配不依赖 active 状态）。");
                }

                InspectGameParamsSource(report, bootstrap);
                InspectNativeLibraryToggle(report, bootstrap);
            }

            foreach (var module in modules)
            {
                if (!collected.Contains(module))
                    report.Warnings.Add($"{Describe(module)} 没有被任何装配入口的模块列表收录——它不会被注册，请加入列表或删除。");
            }

            if (bootstraps.Length > 0 && dispatchers.Length == 0)
            {
                report.Infos.Add(
                    "场景没有 UpdateDispatcher：实现 IUpdate/ILateUpdate/IFixedUpdate 的对象注册时会告警失败。"
                    + "需要逐帧分发就放一个（创建装配骨架会一并生成）。");
            }
        }

        /// <summary>
        /// 模块注册顺序约束（对标 KFramework 的场景结构）：池化 → 玩法 → 流程。
        /// 顺序错位的表现是「玩法系统 OnInit 取不到实例」「流程第一个状态读不到数据」这类
        /// 运行期空值，根因却在前面的注册顺序——所以在编辑器期按装配入口的模块列表顺序检查。
        /// </summary>
        private static void InspectModuleOrder(Report report, ArchitectureBootstrap[] bootstraps)
        {
            foreach (var bootstrap in bootstraps)
            {
                var declared = SceneQuery.ReadSerializedArray<ModuleNode>(bootstrap, "_modules");
                if (declared == null) continue;

                var pool = IndexOfFirst<PawnModule>(declared);
                var gameplay = IndexOfFirst<GameplayModule>(declared);
                var flow = IndexOfFirst<FlowModule>(declared);

                if (pool >= 0 && gameplay >= 0 && gameplay < pool)
                {
                    report.Errors.Add(
                        $"{Describe(bootstrap)} 的模块顺序把玩法（第 {gameplay} 项）排在了对象池（第 {pool} 项）之前——"
                        + "玩法系统的 OnInit 会先于池注册实例发生，取不到从实例。请把玩法放到对象池之后。");
                }

                if (gameplay >= 0 && flow >= 0 && flow < gameplay)
                {
                    report.Errors.Add(
                        $"{Describe(bootstrap)} 的模块顺序把流程（第 {flow} 项）排在了玩法（第 {gameplay} 项）之前——"
                        + "流程初始状态会在玩法数据灌装之前运行，第一个状态的读数是空值。请把流程放到玩法之后。");
                }
            }
        }

        private static int IndexOfFirst<T>(ModuleNode[] modules) where T : ModuleNode
        {
            for (var i = 0; i < modules.Length; i++)
            {
                if (modules[i] is T) return i;
            }

            return -1;
        }

        private static void InspectModules(
            Report report,
            ArchitectureBootstrap[] bootstraps,
            ModuleNode[] modules,
            SystemNode[] systems)
        {
            var owners = new Dictionary<SystemNode, string>();

            foreach (var module in modules)
            {
                var declared = SceneQuery.ReadSerializedArray<SystemNode>(module, "_systems");
                if (declared == null)
                {
                    report.Errors.Add($"{Describe(module)} 读不到系统列表字段 _systems——可能是代码与工具版本不一致。");
                    continue;
                }

                var seen = new HashSet<SystemNode>();
                for (var i = 0; i < declared.Length; i++)
                {
                    var system = declared[i];
                    if (system == null)
                    {
                        report.Errors.Add($"{Describe(module)} 的系统列表第 {i} 项是空槽位——运行期会直接抛异常，请补齐或删除该条目。");
                        continue;
                    }

                    if (!seen.Add(system))
                        report.Errors.Add($"{Describe(system)} 在 {Describe(module)} 的系统列表里重复出现。");

                    if (owners.TryGetValue(system, out var firstOwner))
                        report.Errors.Add($"{Describe(system)} 同时被 {firstOwner} 与 {Describe(module)} 收集——一个系统实例只能属于一个模块。");
                    else
                        owners[system] = Describe(module);

                    if (!system.gameObject.activeInHierarchy)
                        report.Warnings.Add($"{Describe(system)} 所在对象未启用，但仍会被注册。");
                }
            }

            foreach (var system in systems)
            {
                if (!owners.ContainsKey(system))
                    report.Warnings.Add($"{Describe(system)} 没有被任何模块的系统列表收录——它不会被注册，请加入某个模块或删除。");
            }

            if (systems.Length > 0 && modules.Length == 0)
                report.Errors.Add($"场景里有 {systems.Length} 个 SystemNode，却没有 ModuleNode——系统必须由模块收集。");

            if (bootstraps.Length > 1 && modules.Length > 0)
                report.Infos.Add("多装配入口的场景下，模块归属由各自的模块列表决定；请确认没有跨入口引用同一个模块。");
        }

        private static void InspectUpdateDispatchers(Report report, UpdateDispatcher[] dispatchers)
        {
            if (dispatchers.Length > 1)
            {
                report.Errors.Add(
                    $"场景里有 {dispatchers.Length} 个 UpdateDispatcher——第二个会在运行期自我停用，逐帧驱动会变得不可预期；请只保留一个。");
            }
        }

        private static void InspectLooseControllers(
            Report report,
            ControllerNode[] controllers,
            ArchitectureBootstrap[] bootstraps)
        {
            if (controllers.Length == 0 || bootstraps.Length > 0) return;

            report.Warnings.Add(
                $"场景里有 {controllers.Length} 个 ControllerNode，却没有装配入口——这些脚本运行时取架构会抛异常"
                + "（若装配入口在别的常驻场景里，可忽略本提示）。");
        }

        /// <summary>
        /// 找出「实现了核心接口却不是适配层组件基类派生」的组件：它们的类型无法被 Inspector 列表引用，
        /// 是最容易憋住的装配坑（看起来写了系统，实际永远不会被注册）。
        /// </summary>
        private static void InspectUnpickableLayerComponents(Report report, Scene scene)
        {
            foreach (var behaviour in SceneQuery.FindComponents<MonoBehaviour>(scene))
            {
                if (behaviour == null) continue;

                if (behaviour is ISystem && !(behaviour is SystemNode))
                {
                    report.Warnings.Add(
                        $"{Describe(behaviour)} 实现了 ISystem，但不是 SystemNode 派生——"
                        + "模块的系统列表只收 SystemNode，它不会被注册；请改成继承 SystemNode，或用模块 AddSystem 在代码里装配。");
                    continue;
                }

                if (behaviour is IModule && !(behaviour is ModuleNode))
                {
                    report.Warnings.Add(
                        $"{Describe(behaviour)} 实现了 IModule，但不是 ModuleNode 派生——"
                        + "装配入口的模块列表只收 ModuleNode，它不会被注册；请改成继承 ModuleNode。");
                }
            }
        }

        private static void InspectGameParamsSource(Report report, ArchitectureBootstrap bootstrap)
        {
            var textAsset = SceneQuery.ReadSerializedField<TextAsset>(bootstrap, "_gameParamsJson");
            var filePath = SceneQuery.ReadSerializedField<string>(bootstrap, "_gameParamsFilePath") ?? string.Empty;
            if (textAsset != null || !string.IsNullOrWhiteSpace(filePath))
            {
                if (!string.IsNullOrWhiteSpace(filePath) && !System.IO.Path.IsPathRooted(filePath))
                {
                    report.Infos.Add(
                        $"{Describe(bootstrap)} 的 GameParams 走文件路径 '{filePath}'（相对 StreamingAssets）——"
                        + "Android 上 StreamingAssets 在 APK 内读不到文件，建议改用 TextAsset。");
                }

                return;
            }

            var utilityTypes = SceneQuery.ReadUtilityTypes(bootstrap, report);
            var declaresGameParams = false;
            foreach (var type in utilityTypes)
            {
                if (type == typeof(GameParams)) declaresGameParams = true;
            }

            if (declaresGameParams)
            {
                report.Warnings.Add(
                    $"{Describe(bootstrap)} 在 UtilityTypes 里声明了 GameParams，却没有配置 JSON 源——"
                    + "运行期装配会直接抛异常；请指定 TextAsset/文件路径（若已覆写 LoadGameParamsJson 走自定义来源，可忽略本提示）。");
            }
            else if (utilityTypes.Length > 0)
            {
                report.Infos.Add($"{Describe(bootstrap)} 声明的 Utility 类型：{JoinTypeNames(utilityTypes)}（代码声明，Inspector 不可见）。");
            }
        }

        private static void InspectNativeLibraryToggle(Report report, ArchitectureBootstrap bootstrap)
        {
            if (!SceneQuery.ReadSerializedField<bool>(bootstrap, "_loadNativeAlgorithms")) return;

            var explicitPath = SceneQuery.ReadSerializedField<string>(bootstrap, "_nativeLibraryPath") ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(explicitPath)) return;

            if (NativeLoader.ResolveDefaultLibraryPath() == null)
            {
                report.Warnings.Add(
                    $"{Describe(bootstrap)} 打开了原生算法库加载，但默认候选路径里没有 {NativeLoader.PlatformLibraryFileName}"
                    + "——启动会告警且算法调用会抛异常；请放好库文件或填写显式路径。");
            }
        }

        private static string JoinTypeNames(Type[] types)
        {
            var names = new List<string>(types.Length);
            foreach (var type in types) names.Add(type?.Name ?? "<null>");
            return string.Join(", ", names);
        }

        private static string Describe(Component component)
        {
            if (component == null) return "<null>";
            var path = SceneQuery.HierarchyPath(component.gameObject);
            return $"{component.GetType().Name}（{path}）";
        }

        private static string Describe(IEnumerable<Component> components)
        {
            var names = new List<string>();
            foreach (var component in components) names.Add(Describe(component));
            return string.Join("、", names);
        }
    }

    /// <summary>编辑器工具共用的场景查询与只读反射（都在编辑器期使用，不进运行时代码）。</summary>
    internal static class SceneQuery
    {
        private const BindingFlags SerializedFieldFlags = BindingFlags.Instance | BindingFlags.NonPublic;

        /// <summary>取场景内全部（含未启用对象）指定组件。用根对象遍历而非 FindObjectsOfType：作用域明确、无 API 弃用风险。</summary>
        internal static T[] FindComponents<T>(Scene scene) where T : Component
        {
            var roots = scene.GetRootGameObjects();
            var found = new List<T>();
            foreach (var root in roots)
            {
                if (root == null) continue;
                found.AddRange(root.GetComponentsInChildren<T>(true));
            }

            return found.ToArray();
        }

        /// <summary>读私有 [SerializeField] 数组字段；字段不存在返回 null（由调用方报告为工具/代码不同步）。</summary>
        internal static T[]? ReadSerializedArray<T>(object target, string fieldName) where T : UnityEngine.Object
        {
            var value = ReadField(target, fieldName);
            return value as T[];
        }

        /// <summary>读私有 [SerializeField] 字段；字段不存在返回 default。</summary>
        internal static T? ReadSerializedField<T>(object target, string fieldName) =>
            ReadField(target, fieldName) is T value ? value : default;

        /// <summary>
        /// 读入口声明的 <c>UtilityTypes</c>（protected virtual 属性，Inspector 里看不到）。
        /// Utility 类型是纯代码声明，这里读一次让校验能发现「声明了 GameParams 却没给 JSON 源」这类运行期才炸的配置。
        /// </summary>
        internal static Type[] ReadUtilityTypes(ArchitectureBootstrap bootstrap, KorloAssemblyValidator.Report report)
        {
            try
            {
                var property = bootstrap.GetType().GetProperty(
                    "UtilityTypes", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (property == null) return Type.EmptyTypes;
                return property.GetValue(bootstrap) as Type[] ?? Type.EmptyTypes;
            }
            catch (Exception error)
            {
                report.Warnings.Add($"{bootstrap.GetType().Name} 的 UtilityTypes 读取失败（属性实现有副作用？）：{error.Message}");
                return Type.EmptyTypes;
            }
        }

        /// <summary>层级路径（联调定位用）。</summary>
        internal static string HierarchyPath(GameObject gameObject)
        {
            var path = gameObject.name;
            var parent = gameObject.transform.parent;
            while (parent != null)
            {
                path = parent.name + "/" + path;
                parent = parent.parent;
            }

            return path;
        }

        private static object? ReadField(object target, string fieldName)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField(fieldName, SerializedFieldFlags);
                if (field != null) return field.GetValue(target);
            }

            return null;
        }
    }
}
