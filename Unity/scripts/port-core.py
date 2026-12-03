#!/usr/bin/env python3
"""Korlo Core 移植：上游（.NET 8 / 文件作用域 namespace / 隐式 using）↔ Unity 档位。

用法（在 Unity/ 目录下执行）：
    python3 scripts/port-core.py to-unity    ../KorloCore      Runtime/Core
    python3 scripts/port-core.py to-upstream Runtime/Core      ../KorloCore

只做机械等价的改写（迁移记录见 README「与上游的差异」）：
- namespace：文件作用域 ↔ 块级
- using：上游隐式 → Unity 显式（按用到的类型补）
- 语义差异（JSON/判空/随机数/原生库）不改：那四类必须逐文件人工对照，脚本遇到会报错退出。
"""

import re
import sys
import textwrap
from pathlib import Path

# 不允许机械转换的 API（遇到就说明这个文件要人工处理）
MANUAL_MARKERS = [
    "System.Text.Json",
    "ArgumentNullException.ThrowIfNull",
    "Random.Shared",
    "NativeLibrary.",
    "TimeProvider",
    "System.Half",
]

USING_RULES = [
    # 注意：DeviceType/GameplayData 这类复合名不能命中，用后顾断言排除「前面是字母」的情况
    ("using System;", re.compile(r"\b(Action|Func<|\w*Exception|IDisposable|IEquatable<|Array\.|Math\.|StringComparison|DateTime|TimeSpan|Guid|EventArgs|EventHandler)\b|(?<![A-Za-z])Type\b|(?<![A-Za-z])Enum\b")),
    ("using System.Collections.Generic;", re.compile(r"\b(List<|Dictionary<|IEnumerable<|IReadOnlyList<|IReadOnlyDictionary<|HashSet<|Queue<|Stack<|KeyValuePair<)[^>]*>")),
    ("using System.Linq;", re.compile(r"\.(Select|Where|ToArray|ToList|Any|All|Count|First|FirstOrDefault|OrderBy|Distinct)\s*\(")),
]


def split_namespace(text):
    """返回 (header, namespace_name, body_lines, footer_kind)。"""
    m = re.search(r"^namespace\s+([\w.]+)\s*;\s*$", text, re.M)
    if m:
        before = text[: m.start()]
        after = text[m.end():]
        return before, m.group(1), after, "file_scoped"

    m = re.search(r"^namespace\s+([\w.]+)\s*\{\s*$", text, re.M)
    if m:
        before = text[: m.start()]
        after = text[m.end():]
        # 去掉最后一个配对的 '}'
        idx = after.rfind("}")
        if idx < 0:
            raise SystemExit("块级 namespace 找不到结尾的 }")
        body = after[:idx] + after[idx + 1:]
        return before, m.group(1), body, "block"

    raise ManualPortRequired("无 namespace 声明（如 AssemblyInfo）")


def dedent(text):
    """去掉公共缩进（顶层 0 缩进时原样返回——不能按固定 4 格盲减）。"""
    return textwrap.dedent(text)


def indent(text, width=4):
    pad = " " * width
    return "\n".join((pad + line) if line.strip() else "" for line in text.splitlines())


def ensure_usings(src):
    """补异地档位需要的显式 using（已有跳过）。"""
    existing = {line.strip() for line in src.splitlines() if line.strip().startswith("using ")}
    missing = [u for u, pat in USING_RULES if u not in existing and pat.search(src)]
    if not missing:
        return src

    m = re.search(r"^namespace\s", src, re.M)
    if not m:
        return src
    head, tail = src[: m.start()], src[m.start():]
    return head + "\n".join(missing) + "\n" + tail


def to_unity(src):
    check_manual(src)
    before, name, body, kind = split_namespace(src)
    if kind == "block":
        return src
    block = f"namespace {name}\n{{\n\n{indent(dedent(body).strip(chr(10)))}\n}}\n"
    head = before.rstrip("\n")
    return ensure_usings((head + "\n" if head else "") + block)


def to_upstream(src):
    before, name, body, kind = split_namespace(src)
    if kind == "file_scoped":
        return src
    # 保留显式 using：上游 ImplicitUsings 下冗余 using 无害，保留可让往返转换保持稳定
    head = before.strip("\n")
    body = dedent(body).strip("\n")
    return (head + "\n\n" if head else "") + f"namespace {name};\n\n{body}\n"


class ManualPortRequired(Exception):
    """该文件含上游专有 API，必须人工移植；调用方跳过它而不是中止整批。"""


def check_manual(src):
    for marker in MANUAL_MARKERS:
        if marker in src:
            raise ManualPortRequired(marker)


def main():
    if len(sys.argv) != 4 or sys.argv[1] not in {"to-unity", "to-upstream"}:
        print(__doc__)
        return 64

    mode, src_dir, dst_dir = sys.argv[1], Path(sys.argv[2]), Path(sys.argv[3])
    if not src_dir.is_dir():
        raise SystemExit(f"源目录不存在：{src_dir}")

    changed = 0
    skipped = 0
    for src in sorted(src_dir.rglob("*.cs")):
        if any(part in {"bin", "obj"} for part in src.parts):
            continue
        rel = src.relative_to(src_dir)
        dst = dst_dir / rel
        text = src.read_text(encoding="utf-8-sig")
        try:
            out = to_unity(text) if mode == "to-unity" else to_upstream(text)
        except ManualPortRequired as exc:
            print(f"跳过（需人工移植，含 {exc}）：{rel}")
            skipped += 1
            continue
        if dst.exists() and dst.read_text(encoding="utf-8-sig") == out:
            continue
        dst.parent.mkdir(parents=True, exist_ok=True)
        dst.write_text(out, encoding="utf-8")
        print(f"{mode}: {rel}")
        changed += 1

    print(f"完成：{changed} 个文件已同步，{skipped} 个需人工移植（已跳过）")
    return 0


if __name__ == "__main__":
    sys.exit(main())

