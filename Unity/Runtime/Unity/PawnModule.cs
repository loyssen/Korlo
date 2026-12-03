using System;
using Korlo.Core;
using UnityEngine;

namespace Korlo.Unity
{
    /// <summary>
    /// 对象池模块组件（对应核心 <see cref="PawnModuleCore"/>，即 KFramework 的 PawnModule）。
    /// Inspector 里登记 Prefab 与注册名，模块初始化时按声明预加载；
    /// 下划线分组随机（Enemy_01/Enemy_02 → 组 Enemy）与精确名语义由核心池保证。
    /// <para>池根节点默认挂在本对象下：池化实例不出场景，回收即隐藏。</para>
    /// </summary>
    public class PawnModule : ModuleHost
    {
        [Serializable]
        public class PrefabEntry
        {
            [Tooltip("注册名（含 _ 自动归入前缀分组，如 Enemy_01 → 组 Enemy）")]
            public string name = string.Empty;

            [Tooltip("池化对象 Prefab（必须带 Pawn 组件）")]
            public Pawn prefab = null!;

            [Tooltip("预加载数量")]
            public int preload;

            [Tooltip("分组随机权重（0 = 永不随机出现）")]
            public int weight = 1;
        }

        [Tooltip("按列表顺序注册；同名重复注册会被核心覆盖并告警")]
        [SerializeField]
        private PrefabEntry[] _prefabs = Array.Empty<PrefabEntry>();

        [Tooltip("池化实例的父节点；留空 = 本对象")]
        [SerializeField]
        private Transform _poolRoot = null!;

        private PawnModuleCore? _core;
        private Transform PoolRoot => _poolRoot != null ? _poolRoot : transform;

        /// <summary>对象池逻辑核（代码装配时可直接注册工厂）。</summary>
        public PawnModuleCore Core => _core ??= new PawnModuleCore(DestroyPawn);

        protected override void OnInit()
        {
            for (var i = 0; i < _prefabs.Length; i++)
            {
                var entry = _prefabs[i];
                if (entry?.prefab == null)
                    throw new InvalidOperationException(
                        $"[{GetType().Name}] 第 {i + 1} 个 Prefab 条目为空——请在 Inspector 补齐或删除该条目。");

                var prefab = entry.prefab;
                var name = entry.name;
                Core.Register(prefab.GetType(), name, () => CreatePawn(prefab, name), entry.preload, entry.weight);
            }

            base.OnInit();
        }

        private Pawn CreatePawn(Pawn prefab, string name)
        {
            var instance = Instantiate(prefab, PoolRoot);
            instance.name = string.IsNullOrEmpty(name) ? prefab.name : $"{name}（池）";
            instance.gameObject.SetActive(false);
            return instance;
        }

        private void DestroyPawn(IPawn pawn)
        {
            if (pawn is Pawn view && view != null) Destroy(view.gameObject);
        }

        /// <summary>租出实例（未注册/分组无匹配返回 null 并报错）。</summary>
        public Pawn? Spawn<T>(string name = "") where T : Pawn =>
            Core.Spawn(typeof(T), name) as Pawn;

        /// <summary>租出的非泛型形态（按运行时类型）。</summary>
        public Pawn? Spawn(Type type, string name) => Core.Spawn(type, name) as Pawn;

        /// <summary>归还实例。</summary>
        public void Despawn(Pawn? pawn) => Core.Despawn(pawn);
    }
}
