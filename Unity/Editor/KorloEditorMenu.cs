using System;
using Korlo.UnityGame;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Korlo.UnityGame.Editor
{
    /// <summary>
    /// Korlo 编辑器菜单：场景装配校验 + 最小装配骨架生成。
    /// <para>
    /// 为什么这么小：运行期装配是显式声明式的（不想用反射扫全场景），
    /// 编辑器侧就只需要补两件事——「声明有没有漏/重」的体检，和「懒得手搓层级」的骨架生成。
    /// </para>
    /// </summary>
    internal static class KorloEditorMenu
    {
        private const string MenuRoot = "Tools/Korlo/";

        [MenuItem(MenuRoot + "校验当前场景装配", false, 100)]
        private static void ValidateActiveScene()
        {
            var scene = SceneManager.GetActiveScene();
            var report = KorloAssemblyValidator.Inspect(scene);
            LogReport(scene, report);

            var head = report.HasErrors
                ? $"发现装配错误（{report.Summary}）\n\n进入播放后大概率会在 Awake 抛异常，详见 Console。"
                : report.Warnings.Count > 0
                    ? $"装配可运行，但有需要注意的地方（{report.Summary}）\n\n详见 Console。"
                    : $"装配校验通过（{report.Summary}）";

            EditorUtility.DisplayDialog("Korlo 装配校验", head, "知道了");
        }

        [MenuItem(MenuRoot + "创建装配骨架", false, 101)]
        private static void CreateAssemblySkeleton()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                Debug.LogError("[Korlo] 没有已打开的活动场景，无法创建装配骨架。");
                return;
            }

            if (SceneQuery.FindComponents<ArchitectureBootstrap>(scene).Length > 0)
            {
                EditorUtility.DisplayDialog(
                    "Korlo 装配骨架",
                    "当前场景已经有 ArchitectureBootstrap 了，未创建（重复的装配入口会在运行期互相打架）。",
                    "知道了");
                return;
            }

            var root = new GameObject("Korlo");
            // 子对象在 root 之下，撤销创建 root 会连整棵子树一起撤销，因此只登记根对象
            Undo.RegisterCreatedObjectUndo(root, "创建 Korlo 装配骨架");

            var bootstrap = root.AddComponent<ArchitectureBootstrap>();
            NewChild(root, "UpdateDispatcher").AddComponent<UpdateDispatcher>();
            var modulesRoot = NewChild(root, "Modules");
            var moduleObject = NewChild(modulesRoot, "DemoModule");
            var module = moduleObject.AddComponent<Module>();
            var systemObject = NewChild(moduleObject, "DemoSystem");
            var system = systemObject.AddComponent<SystemBase>();

            if (!WireReferences(bootstrap, module, system, out var error))
            {
                Object.DestroyImmediate(root);
                Debug.LogError($"[Korlo] 装配骨架创建失败，已回滚：{error}");
                return;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;
            Debug.Log(
                "[Korlo] 已创建装配骨架：Korlo（ArchitectureBootstrap）+ UpdateDispatcher + Modules/DemoModule/DemoSystem。"
                + "把 DemoModule/DemoSystem 换成游戏自己的模块与系统脚本，并在 Tools/Korlo/校验当前场景装配 里体检一次。");
        }

        /// <summary>进入播放前的自动体检：运行期才炸的装配错误，在按下播放时就先说出来。</summary>
        [InitializeOnLoadMethod]
        private static void RegisterPlayModeValidation() =>
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingEditMode) return;

            var scene = SceneManager.GetActiveScene();
            var report = KorloAssemblyValidator.Inspect(scene);
            if (report.HasErrors)
            {
                LogReport(scene, report);
                Debug.LogError("[Korlo] 装配校验发现错误（详见上方日志）——进入播放后大概率在 Awake 抛异常。");
            }
            else if (report.Warnings.Count > 0)
            {
                LogReport(scene, report);
            }
        }

        private static GameObject NewChild(GameObject parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent.transform, false);
            return child;
        }

        /// <summary>把骨架的引用关系写进序列化字段（避免让用户手拖）。字段名变化会在这里报出来，而不是静默生成半成品。</summary>
        private static bool WireReferences(
            ArchitectureBootstrap bootstrap,
            Module module,
            SystemBase system,
            out string error)
        {
            if (!AssignSingleElement(bootstrap, "_modules", module, out error)) return false;
            if (!AssignSingleElement(module, "_systems", system, out error)) return false;
            return true;
        }

        private static bool AssignSingleElement(Object target, string fieldName, Object element, out string error)
        {
            var serializedObject = new SerializedObject(target);
            var property = serializedObject.FindProperty(fieldName);
            if (property == null)
            {
                error = $"{target.GetType().Name}.{fieldName} 字段不存在（字段名变了？请同步修改 KorloEditorMenu）。";
                return false;
            }

            property.arraySize = 1;
            property.GetArrayElementAtIndex(0).objectReferenceValue = element;
            serializedObject.ApplyModifiedProperties();
            error = string.Empty;
            return true;
        }

        private static void LogReport(Scene scene, KorloAssemblyValidator.Report report)
        {
            var sceneName = scene.IsValid() ? scene.name : "<无效场景>";
            Debug.Log($"[Korlo] 场景 '{sceneName}' 装配校验：{report.Summary}");
            foreach (var info in report.Infos) Debug.Log($"[Korlo] · {info}");
            foreach (var warning in report.Warnings) Debug.LogWarning($"[Korlo] · {warning}");
            foreach (var error in report.Errors) Debug.LogError($"[Korlo] · {error}");
        }
    }
}
