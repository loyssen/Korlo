#!/usr/bin/env python3
"""文档结构门禁：校验有效文档的元数据、来源和本地链接，不判断玩法正确性。"""
from pathlib import Path
import argparse
import datetime
import re

FUNCTION_STATES = {"策划中", "开发中", "修复中", "已实现", "已废弃"}
REFERENCE_STATES = {"基准", "参考", "模板", "待终审", "已终审"}
DOMAINS = {"GameDesign", "GameDevolope", "GameManager", "GameData"}


def fields_of(text):
    """读取约定的顶层标量；关联列表不在本检查器的校验范围。"""
    if not text.startswith("---\n"):
        return {}
    end = text.find("\n---", 4)
    if end < 0:
        return {}
    return {match[1]: match[2].strip().strip('"\'') for match in
            re.finditer(r"^([^\s:#]+):[ \t]*(.*)$", text[4:end], re.M)}


def is_placeholder(value):
    return bool(re.search(r"<[^>]+>|\{[^}]+\}", value))


def check(root):
    root = Path(root).resolve()
    vault = root / "Doc"
    files = sorted(p for p in vault.rglob("*.md")
                   if not any(part.startswith(".") for part in p.relative_to(vault).parts)
                   and (len(p.relative_to(vault).parts) == 1
                        or p.relative_to(vault).parts[0] in DOMAINS))
    assets = [p for p in vault.rglob("*") if p.is_file()
              and not any(part.startswith(".") for part in p.relative_to(vault).parts)
              and "多维表格备份" not in p.parts]
    errors = []
    for path in files:
        relative = path.relative_to(root)
        text = path.read_text(encoding="utf-8")
        fields = fields_of(text)
        template = "模板" in path.parts
        def fail(message):
            errors.append(f"{relative}: {message}")
        if path.name not in {"AGENTS.md", "README.md"}:
            task = fields.get("type") in {"task", "task_template"}
            required = ("type", "status", "requester", "start", "depends", "更新日期") if task else ("类型", "状态", "版本", "更新日期")
            for key in required:
                if not fields.get(key):
                    fail(f"缺少或留空字段 {key}")
            state = fields.get("status" if task else "状态")
            allowed = {"todo", "in-progress", "done"} if task else FUNCTION_STATES | REFERENCE_STATES
            if state not in allowed:
                fail(f"非法状态 {state!r}")
            if template and task and fields.get("type") != "task":
                fail("任务模板应直接使用 type: task")
            if template and fields.get("类型") not in {"终审单模板", "框架设计"} and state in {"已实现", "done"}:
                fail("新建模板不能默认完成")
            for key in (("更新日期", "start") if task else ("更新日期",)):
                value = fields.get(key, "")
                if not (template and is_placeholder(value)):
                    try:
                        datetime.date.fromisoformat(value)
                    except ValueError:
                        fail(f"{key} 必须为 YYYY-MM-DD")
            if "GameDevolope" in path.parts and not template and fields.get("类型") not in {"索引", "规范", "设计规范"}:
                source = fields.get("来源策划", "")
                if not re.fullmatch(r"\[\[GameDesign/[^\]]+\]\]", source):
                    fail("具体设计必须以 来源策划 引用 GameDesign/ 库根路径")
        body = re.sub(r"```.*?```|~~~.*?~~~", "", text, flags=re.S)
        body = re.sub(r"<!--.*?-->", "", body, flags=re.S)
        body = re.sub(r"`[^`\n]+`", "", body)
        for raw in re.findall(r"\[\[([^\]]+)\]\]", body):
            target = raw.replace("\\|", "|").split("|")[0].split("#")[0]
            if not target:
                continue
            if is_placeholder(target):
                if not template:
                    fail(f"正式文档链接仍有占位：{target}")
                continue
            candidates = [p for p in assets if p.relative_to(vault).as_posix() == target
                          or p.relative_to(vault).with_suffix("").as_posix() == target]
            local = [p for p in assets if p == path.parent / target or p.with_suffix("") == path.parent / target]
            if local:
                candidates = local
            if not candidates:
                candidates = [p for p in assets if p.as_posix().endswith("/" + target)
                              or p.with_suffix("").as_posix().endswith("/" + target)]
            if len(candidates) != 1:
                fail(f"Wiki 链接 {target!r} 匹配 {len(candidates)} 个目标，请使用明确路径")
        for target in re.findall(r"\]\(([^)]+)\)", body):
            target = target.strip().strip("<>").split("#")[0]
            if not target or re.match(r"[A-Za-z][\w+.-]*:", target):
                continue
            if is_placeholder(target):
                if not template:
                    fail(f"正式文档链接仍有占位：{target}")
                continue
            if not (path.parent / target).exists():
                fail(f"本地链接不存在：{target}")
    return files, errors


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    # 文档库在 Godot 工程根下的 Doc/；脚本在 <仓库根>/Godot/Scripts，上一级是 Godot 工程根
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[1])
    args = parser.parse_args()
    files, errors = check(args.root)
    for error in errors:
        print(error)
    print(f"[Docs] files={len(files)} FAIL={len(errors)}")
    return bool(errors)


if __name__ == "__main__":
    raise SystemExit(main())
