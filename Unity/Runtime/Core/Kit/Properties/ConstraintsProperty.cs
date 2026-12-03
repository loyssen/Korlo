using System;
namespace Korlo.Core
{

    /// <summary>
    /// 约束属性（拒绝写入语义）——值写入前经约束谓词校验，
    /// 越界值被拒绝整次写入（停留旧值，而非截断），通过后触发变更回调。
    /// 注意：封顶/吸收语义（如上限封顶）需调用方显式 min/max 后再赋值。
    /// </summary>
    public class ConstraintsProperty<T>
    {
        private T _value;
        private Func<T, bool>? _constraint;
        private Action<T>? _onChanged;

        /// <summary>
        /// 当前值。赋值先过约束谓词：不满足则整次写入被拒绝（保持旧值）；
        /// 满足则写入并触发变更回调。
        /// </summary>
        public T Value
        {
            get => _value;
            set
            {
                if (_constraint == null || _constraint(value))
                {
                    _value = value;
                    _onChanged?.Invoke(_value);
                }
            }
        }

        public ConstraintsProperty(T defaultValue) => _value = defaultValue;

        /// <summary>添加约束谓词（仅一个，后设覆盖先设）。</summary>
        /// <param name="constraint">约束谓词：返回 true 允许写入</param>
        public void AddConstraints(Func<T, bool> constraint) => _constraint = constraint;

        /// <summary>注册值变更回调（仅一个，后设覆盖先设；重复订阅需调用方自行管理）。</summary>
        public void Register(Action<T> onChanged) => _onChanged = onChanged;
    }
}
