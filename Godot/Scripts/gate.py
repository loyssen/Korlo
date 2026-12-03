#!/usr/bin/env python3
"""跨平台门禁：文档、导出、构建、单测与 Godot 冒烟，共用一个实现。"""
import argparse
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]   # 仓库根
GODOT = Path(__file__).resolve().parents[1]  # Godot 工程根


class GateError(RuntimeError):
    """门禁失败，携带可供调用方识别的退出码。"""

    def __init__(self, message, code=1):
        super().__init__(message)
        self.code = code if 0 < code < 256 else 1


def run(command, timeout=None):
    """不经 shell 执行参数列表；合并日志，非零退出或超时即失败。"""
    env = dict(os.environ, PYTHONIOENCODING="utf-8", PYTHONUTF8="1")
    try:
        result = subprocess.run(command, cwd=ROOT, env=env, stdout=subprocess.PIPE,
                                stderr=subprocess.STDOUT, encoding="utf-8",
                                errors="replace", timeout=timeout)
    except subprocess.TimeoutExpired as error:
        output = error.stdout or b""
        if isinstance(output, bytes):
            output = output.decode("utf-8", errors="replace")
        print(output, end="", flush=True)
        raise GateError(f"命令超时（{timeout} 秒）：{command[0]}", 124) from error
    except OSError as error:
        raise GateError(f"无法执行 {command[0]}：{error}") from error
    print(result.stdout, end="", flush=True)
    if result.returncode:
        raise GateError(f"命令失败（退出码 {result.returncode}）：{command[0]}", result.returncode)
    return result.stdout


def require(output, marker, message):
    if marker not in output:
        raise GateError(message)


def run_demo(godot, *args):
    output = run([godot, "--headless", "--fixed-fps", "60", "--path", str(GODOT),
                  "--script", "res://Scripts/smoke.gd", "--quit-after", "800", *args], timeout=90)
    if re.search(r"^\s*(?:ERROR:|SCRIPT ERROR:)|Unhandled exception", output, re.MULTILINE):
        raise GateError("Godot 运行错误")
    return output


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot", help="Godot .NET 可执行文件路径；也可设置 GODOT_BIN")
    args = parser.parse_args(argv)
    godot = args.godot or os.environ.get("GODOT_BIN") or shutil.which("godot-mono") or shutil.which("godot")
    if not godot:
        raise GateError("未找到 Godot .NET，请用 --godot 指定可执行文件或设置 GODOT_BIN。")
    # 相对可执行路径以调用者目录解析；子进程工作目录统一为仓库根。
    if Path(godot).is_file():
        godot = str(Path(godot).resolve())
    python = sys.executable
    print("==== 文档与工具契约 ====", flush=True)
    run([python, "-m", "unittest", "discover", "-s", "Godot/Scripts", "-p", "test_*.py"])
    run([python, "-m", "unittest", "discover", "-s", "Godot/Doc/GameData/tools/Program", "-p", "test_game_params.py"])
    run([python, "Godot/Scripts/check_docs.py"])
    print("==== 1/5 数据管线导出 ====", flush=True)
    output = run([python, "Godot/Doc/GameData/tools/Program/data_converter.py"])
    if not re.search(r"\bFAIL=0\b", output):
        raise GateError("导出门禁未过：缺少 FAIL=0")
    print("==== 2/5 dotnet build ====", flush=True)
    run(["dotnet", "build", "Korlo.sln"])
    print("==== 3/5 dotnet test ====", flush=True)
    run(["dotnet", "test", "Tests/KorloCore.Tests/KorloCore.Tests.csproj", "--no-build"])
    print("==== 4/5 Demo 无头冒烟 ====", flush=True)
    output = run_demo(godot)
    require(output, "[Demo] 伤害系统就绪", "未见到就绪日志")
    require(output, "[Pool] 击杀", "击杀/特效路径未覆盖")
    print("==== 5/5 实体与初始化参数契约 ====", flush=True)
    output = run_demo(godot, "--", "--actor-contract-probe")
    require(output, "[ActorContract] PASS", "实体契约探针未通过")
    require(output, "[GameParams] PASS", "游戏参数初始化探针未通过")
    print("==== 门禁全绿 ====", flush=True)
    return 0


if __name__ == "__main__":
    # Windows 重定向/旧控制台也能记录中文；Python 子进程使用同一解释器和 UTF-8。
    for stream in (sys.stdout, sys.stderr):
        stream.reconfigure(encoding="utf-8", errors="replace")
    try:
        sys.exit(main())
    except GateError as error:
        print(f"门禁失败：{error}", file=sys.stderr)
        sys.exit(error.code)
    except KeyboardInterrupt:
        sys.exit(130)
