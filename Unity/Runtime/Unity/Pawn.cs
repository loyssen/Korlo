using System;
using Korlo.Core;
using UnityEngine;

namespace Korlo.UnityGame
{
    /// <summary>
    /// 池化玩法实体的 Unity 形态（对应核心 <see cref="IPawn"/>）。
    /// 出场 = 显示 + 触发 <see cref="Spawned"/>；回收 = 触发 <see cref="Despawned"/> + 隐藏。
    /// 代次与订阅清理在 <see cref="PawnLifetime"/>（回收只失效，不补发未到达的反馈）。
    /// </summary>
    public class Pawn : MonoBehaviour, IPawn
    {
        /// <summary>本实体的出场代次与订阅登记。</summary>
        public PawnLifetime Lifetime { get; } = new();

        /// <summary>池注册类型键（由对象池写入）。</summary>
        public Type? PoolType { get; set; }

        /// <summary>池注册名键（由对象池写入）。</summary>
        public string PoolName { get; set; } = string.Empty;

        /// <summary>出场回调（重置表现、登记订阅、开始计时）。</summary>
        public event Action? Spawned;

        /// <summary>回收回调（停表、清订阅、复位状态）。</summary>
        public event Action? Despawned;

        void IPawn.OnSpawn()
        {
            gameObject.SetActive(true);
            Spawned?.Invoke();
        }

        void IPawn.OnDespawn()
        {
            Despawned?.Invoke();
            gameObject.SetActive(false);
        }
    }
}
