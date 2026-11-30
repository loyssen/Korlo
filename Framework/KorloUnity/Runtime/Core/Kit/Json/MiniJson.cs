using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Korlo.Core
{
    /// <summary>
    /// 极小 JSON 读取器（零外部依赖）。
    ///
    /// 为什么不用 System.Text.Json：它不属于 .NET Standard 2.1，Unity 也不自带，
    /// 引入会给 UPM 包和核心层添外部依赖；而这里只需要「顶层数组 → 对象 → 标量」这一子集。
    ///
    /// 行为对齐上游（System.Text.Json）的关键点：**数字保留原文、按声明的 Type 延迟解析**，
    /// 因此「超出目标类型范围」「类型不符」都在转换那一刻才失败，错误语义与手写前一致。
    /// </summary>
    internal static class MiniJson
    {
        /// <summary>数字原文。解析期不做范围判断，交给消费方按声明类型转换。</summary>
        internal readonly struct RawNumber
        {
            internal readonly string Text;

            internal RawNumber(string text)
            {
                Text = text;
            }

            public override string ToString() => Text;
        }

        /// <summary>解析「对象数组」；任何非法 JSON 或结构不符都抛 <see cref="FormatException"/>。</summary>
        internal static List<Dictionary<string, object?>> ParseObjectArray(string json)
        {
            if (json == null) throw new FormatException("JSON 内容为 null。");
            var parser = new Parser(json);
            var root = parser.ParseRootValue();
            if (root is List<object?> list)
            {
                var rows = new List<Dictionary<string, object?>>(list.Count);
                foreach (var item in list)
                {
                    if (item is Dictionary<string, object?> row) rows.Add(row);
                    else throw new FormatException("游戏参数元素必须是对象。");
                }
                return rows;
            }
            throw new FormatException("游戏参数必须是数组。");
        }

        private sealed class Parser
        {
            private readonly string _text;
            private int _index;

            internal Parser(string text)
            {
                _text = text;
            }

            internal object? ParseRootValue()
            {
                SkipWhitespace();
                var value = ParseValue();
                SkipWhitespace();
                if (_index != _text.Length) throw Error("JSON 末尾存在多余内容。");
                return value;
            }

            private object? ParseValue()
            {
                if (_index >= _text.Length) throw Error("JSON 意外结束。");
                var c = _text[_index];
                switch (c)
                {
                    case '{': return ParseObject();
                    case '[': return ParseArray();
                    case '"': return ParseString();
                    case 't': Expect("true"); return true;
                    case 'f': Expect("false"); return false;
                    case 'n': Expect("null"); return null;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber();
                        throw Error($"意外的字符 '{c}'。");
                }
            }

            private Dictionary<string, object?> ParseObject()
            {
                var result = new Dictionary<string, object?>(StringComparer.Ordinal);
                _index++; // '{'
                SkipWhitespace();
                if (Peek('}'))
                {
                    _index++;
                    return result;
                }
                while (true)
                {
                    SkipWhitespace();
                    if (!Peek('"')) throw Error("对象的键必须是字符串。");
                    var key = ParseString();
                    SkipWhitespace();
                    if (!Peek(':')) throw Error("对象键后缺少 ':'。");
                    _index++;
                    SkipWhitespace();
                    result[key] = ParseValue();
                    SkipWhitespace();
                    if (Peek(','))
                    {
                        _index++;
                        continue;
                    }
                    if (Peek('}'))
                    {
                        _index++;
                        return result;
                    }
                    throw Error("对象缺少 ',' 或 '}'。");
                }
            }

            private List<object?> ParseArray()
            {
                var result = new List<object?>();
                _index++; // '['
                SkipWhitespace();
                if (Peek(']'))
                {
                    _index++;
                    return result;
                }
                while (true)
                {
                    SkipWhitespace();
                    result.Add(ParseValue());
                    SkipWhitespace();
                    if (Peek(','))
                    {
                        _index++;
                        continue;
                    }
                    if (Peek(']'))
                    {
                        _index++;
                        return result;
                    }
                    throw Error("数组缺少 ',' 或 ']'。");
                }
            }

            private string ParseString()
            {
                var builder = new StringBuilder();
                _index++; // '"'
                while (true)
                {
                    if (_index >= _text.Length) throw Error("字符串未闭合。");
                    var c = _text[_index++];
                    if (c == '"') return builder.ToString();
                    if (c == '\\')
                    {
                        if (_index >= _text.Length) throw Error("转义序列未完成。");
                        var escape = _text[_index++];
                        switch (escape)
                        {
                            case '"': builder.Append('"'); break;
                            case '\\': builder.Append('\\'); break;
                            case '/': builder.Append('/'); break;
                            case 'b': builder.Append('\b'); break;
                            case 'f': builder.Append('\f'); break;
                            case 'n': builder.Append('\n'); break;
                            case 'r': builder.Append('\r'); break;
                            case 't': builder.Append('\t'); break;
                            case 'u':
                                if (_index + 4 > _text.Length) throw Error("\\u 转义不完整。");
                                var hex = _text.Substring(_index, 4);
                                if (!ushort.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code))
                                    throw Error("\\u 转义不是合法十六进制。");
                                builder.Append((char)code);
                                _index += 4;
                                break;
                            default: throw Error($"不支持的转义 '\\{escape}'。");
                        }
                        continue;
                    }
                    if (c < ' ') throw Error("字符串中出现未转义的控制字符。");
                    builder.Append(c);
                }
            }

            private RawNumber ParseNumber()
            {
                var start = _index;
                if (Peek('-')) _index++;
                if (_index >= _text.Length || _text[_index] < '0' || _text[_index] > '9') throw Error("数字格式非法。");
                if (Peek('0'))
                {
                    _index++;
                }
                else
                {
                    while (_index < _text.Length && _text[_index] >= '0' && _text[_index] <= '9') _index++;
                }
                if (Peek('.'))
                {
                    _index++;
                    if (_index >= _text.Length || _text[_index] < '0' || _text[_index] > '9') throw Error("小数部分缺少数字。");
                    while (_index < _text.Length && _text[_index] >= '0' && _text[_index] <= '9') _index++;
                }
                if (_index < _text.Length && (_text[_index] == 'e' || _text[_index] == 'E'))
                {
                    _index++;
                    if (_index < _text.Length && (_text[_index] == '+' || _text[_index] == '-')) _index++;
                    if (_index >= _text.Length || _text[_index] < '0' || _text[_index] > '9') throw Error("指数部分缺少数字。");
                    while (_index < _text.Length && _text[_index] >= '0' && _text[_index] <= '9') _index++;
                }
                return new RawNumber(_text.Substring(start, _index - start));
            }

            private void Expect(string literal)
            {
                if (_index + literal.Length > _text.Length || string.CompareOrdinal(_text, _index, literal, 0, literal.Length) != 0)
                    throw Error($"期望字面量 {literal}。");
                _index += literal.Length;
            }

            private bool Peek(char c) => _index < _text.Length && _text[_index] == c;

            private void SkipWhitespace()
            {
                while (_index < _text.Length)
                {
                    var c = _text[_index];
                    if (c == ' ' || c == '\t' || c == '\n' || c == '\r') _index++;
                    else break;
                }
            }

            private FormatException Error(string message) => new FormatException($"JSON 解析失败（位置 {_index}）：{message}");
        }
    }
}
