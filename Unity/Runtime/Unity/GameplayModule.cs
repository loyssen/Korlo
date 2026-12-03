using System;
using Korlo.Core;
using UnityEngine;

namespace Korlo.UnityGame
{
    /// <summary>
    /// 玩法模块组件（对应核心 <see cref="GameplayModuleBase"/>，即 KFramework 的 Gameplay）。
    /// 承载被动玩法数据流：模板/实例数据底座 + 玩法系统宿主。
    /// <para>必须挂在 Pool 之后、Flow 之前——装配校验会检查这个位置约束。</para>
    /// <para>数据灌装经静态口 <see cref="DataFiller"/> 注入（游戏层在装配前注册），
    /// 编排时机在子级系统注册之前，子系统 OnInit 内即可取用 DataView。</para>
    /// </summary>
    public class GameplayModule : Module
    {
        private readonly GameplayModuleCore _core = new();

        /// <summary>玩法主数据（模块自建自持的唯一数据底座）。</summary>
        public GameplayData Data => _core.Data;

        /// <summary>数据灌装委托（静态注册点，执行一次即清空）。</summary>
        public static Action<GameplayData>? DataFiller
        {
            get => GameplayModuleCore.DataFiller;
            set => GameplayModuleCore.DataFiller = value;
        }

        /// <summary>子系统数据就绪汇总（联调观测用）。</summary>
        public System.Collections.Generic.List<string> SystemDataReport => _core.SystemDataReport;

        protected override void OnBeforeRegisterChildren(IArchitecture architecture)
        {
            _core.Initialize(ChildSystems);
            base.OnBeforeRegisterChildren(architecture);
        }

        protected override void OnDeinit()
        {
            _core.Shutdown();
            base.OnDeinit();
        }

        /// <summary>注册/覆盖单个模板。</summary>
        public void RegisterTemplate(ActorData data) => _core.RegisterTemplate(data);

        /// <summary>注册/覆盖实例（物体生成时；id 必须等于 data.Id）。</summary>
        public void RegisterInstance(string id, ActorData data) => _core.RegisterInstance(id, data);

        /// <summary>注销实例（物体回收时，O(1)）。</summary>
        public bool UnregisterInstance(string id) => _core.UnregisterInstance(id);
    }
}
