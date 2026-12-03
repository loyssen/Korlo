using System;
using System.Collections.Generic;
using System.Globalization;

namespace Korlo.Core
{
    /// <summary>游戏初始化参数工具。一次装载后只读；参数含义与单位由游戏约定，不承载运行状态。</summary>
    public sealed class GameParams : IUtility
    {
        private Dictionary<string, object>? _values;

        /// <summary>是否已成功装载。</summary>
        public bool IsLoaded => _values != null;

        /// <summary>从管线 JSON 数组装载参数；失败不发布半成品，成功后拒绝再次装载。</summary>
        public void LoadJson(string json)
        {
            if (IsLoaded) throw new InvalidOperationException("游戏参数已装载，不支持运行时重载。");
            var rows = MiniJson.ParseObjectArray(json);
            var values = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var row in rows)
            {
                string? name = null;
                try
                {
                    if (!row.TryGetValue("Name", out var rawName)) throw new KeyNotFoundException("缺少字段 Name。");
                    name = rawName as string;
                    if (string.IsNullOrWhiteSpace(name) || name != name.Trim())
                        throw new FormatException("参数名称不能为空或含首尾空白。");
                    if (!row.TryGetValue("Type", out var rawType)) throw new KeyNotFoundException("缺少字段 Type。");
                    var type = rawType as string;
                    if (!row.TryGetValue("Value", out var value)) throw new KeyNotFoundException("缺少字段 Value。");
                    object parsed;
                    switch (type)
                    {
                        case "int":
                            parsed = ParseInt(value);
                            break;
                        case "float":
                            parsed = ParseFloat(value);
                            break;
                        case "double":
                            parsed = ParseDouble(value);
                            break;
                        case "bool":
                            if (!(value is bool boolean)) throw new FormatException("参数须为布尔值。");
                            parsed = boolean;
                            break;
                        case "string":
                            parsed = value as string ?? throw new FormatException("文本参数不能为 null。");
                            break;
                        default: throw new FormatException($"不支持的参数类型：{type}");
                    }
                    if (!values.TryAdd(name, parsed)) throw new FormatException("参数名称重复。");
                }
                catch (Exception error) when (error is FormatException or InvalidOperationException or KeyNotFoundException)
                {
                    throw new FormatException($"游戏参数「{name ?? "<未命名>"}」无效：{error.Message}", error);
                }
            }
            _values = values;
        }

        private static object ParseInt(object? value)
        {
            if (!(value is MiniJson.RawNumber number) || !int.TryParse(number.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
                throw new FormatException("参数须为 32 位整数。");
            return result;
        }

        private static object ParseFloat(object? value)
        {
            if (!(value is MiniJson.RawNumber number)
                || !float.TryParse(number.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var result)
                || !float.IsFinite(result))
                throw new FormatException("参数须为有限单精度数。");
            return result;
        }

        private static object ParseDouble(object? value)
        {
            if (!(value is MiniJson.RawNumber number)
                || !double.TryParse(number.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var result)
                || !double.IsFinite(result))
                throw new FormatException("参数须为有限双精度数。");
            return result;
        }

        /// <summary>按准确名称与类型读取默认值；不做隐式类型转换或缺键回退。</summary>
        public T Get<T>(string name)
        {
            if (_values == null) throw new InvalidOperationException("游戏参数尚未装载，请在 Utility 配置阶段装载。");
            if (!_values.TryGetValue(name, out var value))
                throw new KeyNotFoundException($"游戏参数「{name}」不存在，请检查游戏参数表。");
            if (value.GetType() != typeof(T))
                throw new InvalidOperationException($"游戏参数「{name}」类型为 {value.GetType().Name}，请求类型为 {typeof(T).Name}。");
            return (T)value;
        }
    }
}
