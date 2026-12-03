using System;
namespace Korlo.Core
{

    /// <summary>可读写绑定属性接口。</summary>
    public interface IBindableProperty<T> : IReadonlyBindableProperty<T>
    {
        new T Value { get; set; }

        /// <summary>赋值但不触发变更事件（恢复快照等场景）。</summary>
        void SetValueWithoutEvent(T newValue);
    }

    /// <summary>只读绑定属性接口。</summary>
    public interface IReadonlyBindableProperty<T> : IEasyEvent
    {
        T Value { get; }

        /// <summary>注册并立即以当前值回调一次。</summary>
        IUnRegister RegisterWithInitValue(Action<T> onValueChanged);

        IUnRegister Register(Action<T> onValueChanged);

        void UnRegister(Action<T> onValueChanged);
    }

    /// <summary>
    /// 绑定属性。赋值与变更通知合一（Data 层状态变更通知上层表现的推荐载体）；
    /// 值相等（按比较器）不触发事件。
    /// 比较器为实例级（不同于 QF 的静态全局比较器，多实例互不干扰）。
    /// </summary>
    public class BindableProperty<T> : IBindableProperty<T>
    {
        private readonly EasyEvent<T> _onValueChanged = new();
        private Func<T, T, bool>? _comparer;

        public BindableProperty(T defaultValue = default!, Func<T, T, bool>? comparer = null)
        {
            mValue = defaultValue;
            _comparer = comparer;
        }

        protected T mValue;

        /// <summary>设置实例级比较器（流式，配置期使用）。</summary>
        public BindableProperty<T> WithComparer(Func<T, T, bool> comparer)
        {
            _comparer = comparer;
            return this;
        }

        public T Value
        {
            get => GetValue();
            set
            {
                if (value == null && mValue == null) return;
                if (value != null && Equals(value, mValue)) return;

                SetValue(value);
                _onValueChanged.Trigger(value);
            }
        }

        /// <summary>值相等判定：默认走比较器，未设置则用默认相等比较。</summary>
        protected virtual bool Equals(T a, T b) => _comparer?.Invoke(a, b) ?? System.Collections.Generic.EqualityComparer<T>.Default.Equals(a, b);

        protected virtual void SetValue(T newValue) => mValue = newValue;

        protected virtual T GetValue() => mValue;

        public void SetValueWithoutEvent(T newValue) => mValue = newValue;

        public IUnRegister Register(Action<T> onValueChanged) => _onValueChanged.Register(onValueChanged);

        public IUnRegister RegisterWithInitValue(Action<T> onValueChanged)
        {
            onValueChanged(mValue);
            return Register(onValueChanged);
        }

        public void UnRegister(Action<T> onValueChanged) => _onValueChanged.UnRegister(onValueChanged);

        IUnRegister IEasyEvent.Register(Action onEvent) => Register(_ => onEvent());

        public override string ToString() => Value?.ToString() ?? string.Empty;
    }
}
