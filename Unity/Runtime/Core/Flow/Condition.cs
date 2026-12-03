using System;
namespace Korlo.Core
{

    /// <summary>数据比较运算（数据驱动条件用；管线生成的条件结构经 using 引用本枚举——唯一所有权在 Core）。</summary>
    public enum CompareOp
    {
        /// <summary>≥</summary>
        GreaterEqual,

        /// <summary>&gt;</summary>
        Greater,

        /// <summary>=（浮点近似相等）</summary>
        Equal,

        /// <summary>&lt;</summary>
        Less,

        /// <summary>≤</summary>
        LessEqual,

        /// <summary>≠（浮点近似不等）</summary>
        NotEqual,
    }

    /// <summary>
    /// 数据驱动条件（流程转换的数据条件）。配置化转换规则的载体：
    /// <see cref="PropertyPath"/> = "类型名.成员名"——类型短名从架构已注册数据解析（GetByType 取实例），
    /// 成员为 BindableProperty 时直绑其 Value 为强类型委托（热路径零反射）；
    /// 类型名带 <c>*</c> 后缀经 <see cref="AbstractData.GetSubModel"/> 重定向子数据对象。
    /// 比较值可为常量或另一条数据路径（<see cref="UseReference"/>——数据比数据）。
    /// <see cref="IsMet"/> 惰性缓存比较闭包，由状态机每帧轮询——数据一变下一帧即生效，
    /// 无需事件协议与订阅清理。设计意图见框架设计文档 §9.3。
    /// </summary>
    public sealed class Condition
    {
        /// <summary>数据路径："类型名.成员名"（类型名带 * 后缀走索引器重定向子数据）。</summary>
        public string PropertyPath = string.Empty;

        /// <summary>启用索引器重定向（配合 <see cref="Index"/>）。</summary>
        public bool UseIndex;

        /// <summary>索引器键（重定向到子数据对象）。</summary>
        public string Index = string.Empty;

        /// <summary>比较运算。</summary>
        public CompareOp Op;

        /// <summary>比较值为另一条数据路径（而非常量）。</summary>
        public bool UseReference;

        /// <summary>常量比较值。</summary>
        public float CompareValue;

        /// <summary>参照数据路径（UseReference 时生效）。</summary>
        public string ReferencePath = string.Empty;

        /// <summary>参照路径启用索引器重定向。</summary>
        public bool RefUseIndex;

        /// <summary>参照路径索引器键。</summary>
        public string RefIndex = string.Empty;

        private const float Epsilon = 1e-6f;

        private Func<float>? _getter;
        private Func<float>? _refGetter;
        private Func<bool>? _check;

        public Condition()
        {
        }

        public Condition(string propertyPath, CompareOp op, float compareValue)
        {
            PropertyPath = propertyPath;
            Op = op;
            CompareValue = compareValue;
        }

        /// <summary>条件是否满足（首次调用惰性绑定并缓存；后续为直调）。</summary>
        public bool IsMet(IArchitecture architecture)
        {
            if (_check == null) Build(architecture);
            return _check?.Invoke() ?? false;
        }

        private void Build(IArchitecture architecture)
        {
            if (string.IsNullOrEmpty(PropertyPath)) return;

            var dot = PropertyPath.LastIndexOf('.');
            if (dot < 0) return;

            BindGetter(architecture, PropertyPath[..dot], PropertyPath[(dot + 1)..],
                UseIndex ? Index : null, out _getter);
            if (_getter == null) return;

            if (UseReference && !string.IsNullOrEmpty(ReferencePath))
            {
                var refDot = ReferencePath.LastIndexOf('.');
                if (refDot >= 0)
                    BindGetter(architecture, ReferencePath[..refDot], ReferencePath[(refDot + 1)..],
                        RefUseIndex ? RefIndex : null, out _refGetter);
            }

            var op = Op;
            _check = () =>
            {
                var value = _getter();
                var target = UseReference && _refGetter != null ? _refGetter() : CompareValue;
                return op switch
                {
                    CompareOp.GreaterEqual => value >= target,
                    CompareOp.Greater => value > target,
                    CompareOp.Equal => Math.Abs(value - target) < Epsilon,
                    CompareOp.Less => value < target,
                    CompareOp.LessEqual => value <= target,
                    CompareOp.NotEqual => Math.Abs(value - target) >= Epsilon,
                    _ => false,
                };
            };
        }

        /// <summary>
        /// 解析数据路径并绑定取值委托：类型短名 → 架构已注册数据类型 → GetByType 实例 →
        /// （索引器重定向 GetSubModel）→ 成员反射定位 → BindableProperty 直绑 Value / 普通数值成员轮询。
        /// </summary>
        private static void BindGetter(IArchitecture architecture, string typeName, string memberName,
            string? index, out Func<float>? getter)
        {
            getter = null;

            var type = ResolveDataType(architecture, typeName, out var hasIndexer);
            if (type == null)
            {
                KorloLog.Error($"[Condition] 未找到数据类型 '{typeName}'（须注册为 IData 后条件方可引用）");
                return;
            }

            var instance = architecture.GetByType(type);
            if (instance == null)
            {
                KorloLog.Error($"[Condition] 数据 '{typeName}' 未注册实例");
                return;
            }

            // 索引器重定向：经 GetSubModel 切换到子数据对象
            if (hasIndexer && !string.IsNullOrEmpty(index) && instance is AbstractData data)
            {
                var sub = data.GetSubModel(index);
                if (sub == null)
                {
                    KorloLog.Error($"[Condition] '{typeName}' 的子数据（索引 {index}）为空");
                    return;
                }

                instance = sub;
                type = sub.GetType();
            }

            var field = type.GetField(memberName);
            var prop = type.GetProperty(memberName);
            if (field == null && prop == null)
            {
                KorloLog.Error($"[Condition] 成员 '{memberName}' 在 {type.Name} 上不存在");
                return;
            }

            var memberType = field?.FieldType ?? prop!.PropertyType;
            var valueProp = memberType.GetProperty("Value"); // BindableProperty<T> 检测
            if (valueProp != null)
            {
                var bindable = field != null ? field.GetValue(instance) : prop!.GetValue(instance);
                if (bindable == null) return;

                var getMethod = valueProp.GetGetMethod()!;
                var valueType = valueProp.PropertyType;
                if (valueType == typeof(int))
                {
                    var typed = (Func<int>)Delegate.CreateDelegate(typeof(Func<int>), bindable, getMethod);
                    getter = () => typed();
                }
                else if (valueType == typeof(float))
                {
                    var typed = (Func<float>)Delegate.CreateDelegate(typeof(Func<float>), bindable, getMethod);
                    getter = () => typed();
                }
                else if (valueType == typeof(bool))
                {
                    var typed = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), bindable, getMethod);
                    getter = () => typed() ? 1f : 0f;
                }
                else
                {
                    getter = () => Convert.ToSingle(valueProp.GetValue(bindable));
                }
            }
            else if (memberType == typeof(int) || memberType == typeof(float))
            {
                // 普通数值成员：反射轮询（推荐业务数据走 BindableProperty 获得直绑性能）
                getter = () => Convert.ToSingle(
                    field != null ? field.GetValue(instance) : prop!.GetValue(instance));
            }
            else
            {
                KorloLog.Error($"[Condition] 成员 '{memberName}'（{memberType.Name}）不是可比较的数值类型");
            }
        }

        private static Type? ResolveDataType(IArchitecture architecture, string typeName, out bool hasIndexer)
        {
            // * 号标注带索引器的类名
            hasIndexer = typeName.EndsWith('*');
            if (hasIndexer)
                typeName = typeName[..^1];

            foreach (var type in architecture.GetRegisteredDataTypes())
            {
                if (type.Name == typeName)
                    return type;
            }

            return null;
        }
    }
}
