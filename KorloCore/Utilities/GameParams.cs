using System.Text.Json;

namespace Korlo.Core;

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
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
            throw new FormatException("游戏参数必须是数组。");
        var values = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var row in document.RootElement.EnumerateArray())
        {
            string? name = null;
            try
            {
                name = row.GetProperty("Name").GetString();
                if (string.IsNullOrWhiteSpace(name) || name != name.Trim())
                    throw new FormatException("参数名称不能为空或含首尾空白。");
                var type = row.GetProperty("Type").GetString();
                var value = row.GetProperty("Value");
                object parsed;
                switch (type)
                {
                    case "int": parsed = value.GetInt32(); break;
                    case "float":
                        var single = value.GetSingle();
                        if (!float.IsFinite(single)) throw new FormatException("参数须为有限单精度数。");
                        parsed = single;
                        break;
                    case "double":
                        var number = value.GetDouble();
                        if (!double.IsFinite(number)) throw new FormatException("参数须为有限双精度数。");
                        parsed = number;
                        break;
                    case "bool": parsed = value.GetBoolean(); break;
                    case "string": parsed = value.GetString() ?? throw new FormatException("文本参数不能为 null。"); break;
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
