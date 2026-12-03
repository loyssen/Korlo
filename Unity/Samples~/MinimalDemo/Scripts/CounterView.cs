using Korlo.Core;
using Korlo.Unity;
using UnityEngine;
using UnityEngine.UI;

namespace Korlo.Samples.MinimalDemo
{
    /// <summary>
    /// 示例表现层：显示计数、把按钮点击翻译成命令。
    /// <para>
    /// 它不认识 CounterSystem，也不直接改 CounterData——只做两件事：
    /// 读绑定属性做显示、发命令表达玩家意图。这正是分层规则想要的样子。
    /// </para>
    /// </summary>
    public sealed class CounterView : ControllerNode
    {
        [Tooltip("显示计数的 Text（本示例用旧版 UI Text，避免依赖 TMP 资源导入）。")]
        [SerializeField]
        private Text? _label = null;

        [Tooltip("加一按钮；留空时示例只做显示（Console 会提示未接线）。")]
        [SerializeField]
        private Button? _button = null;

        private void Start()
        {
            // 参数与数据都在这里取一次：Utility 在装配阶段已就绪，Data 在 Initialize 后可用
            var title = GetUtility<GameParams>().Get<string>("TitleText");
            var data = GetData<CounterData>();

            data.Count.RegisterWithInitValue(count => Render(title, count, data.MaxCount))
                .UnRegisterWhenDestroyed(this);

            if (_button != null)
            {
                _button.onClick.AddListener(OnIncrementClicked);
            }
            else
            {
                KorloLog.Error("[MinimalDemo] CounterView 的按钮引用未接线——把 Button 拖到 Inspector 的 Button 槽位。");
            }
        }

        private void OnDestroy()
        {
            if (_button != null) _button.onClick.RemoveListener(OnIncrementClicked);
        }

        private void OnIncrementClicked()
        {
            if (GetData<CounterData>().IsAtMax)
            {
                // 反馈可读性：到上限时给出明确提示，而不是点了没反应
                KorloLog.Info("[MinimalDemo] 已达计数上限（改 GameParams.json 的 MaxCount 可调）");
            }

            SendCommand<IncrementCountCommand>();
        }

        private void Render(string title, int count, int maxCount)
        {
            if (_label == null)
            {
                KorloLog.Error("[MinimalDemo] CounterView 的 Label 引用未接线——把 Text 拖到 Inspector 的 Label 槽位。");
                return;
            }

            _label.text = $"{title}\nCount: {count} / {maxCount}";
        }
    }
}
