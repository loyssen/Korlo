using System.Text.Json;
using Godot;

namespace Korlo.Demo;

/// <summary>
/// 数据管线 json 模板加载器：读取 res://GameData/ 下的直出产物，
/// 反序列化为生成类数组（生成类为公共字段形态，须 IncludeFields）。
/// 供数据域的懒灌装器消费（RegisterLazyFill → EnsureLoaded 按需触发）。
/// </summary>
public static class JsonTemplateLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        IncludeFields = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    public static T[] Load<T>(string resPath)
    {
        using var file = Godot.FileAccess.Open(resPath, Godot.FileAccess.ModeFlags.Read);
        if (file == null)
        {
            var error = Godot.FileAccess.GetOpenError();
            GD.PushError($"[JsonTemplateLoader] 无法打开 {resPath}（错误：{error}）");
            return Array.Empty<T>();
        }

        var json = file.GetAsText();
        return JsonSerializer.Deserialize<T[]>(json, Options) ?? Array.Empty<T>();
    }
}
