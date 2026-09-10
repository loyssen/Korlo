#!/usr/bin/env bash
# Korlo 门禁：先生成再构建，验证 Core、Demo 与实体适配契约。
set -euo pipefail
cd "$(dirname "$0")/.."

echo '════ 文档与工具契约 ════'
python3 -m unittest discover -s Scripts -p 'test_*.py'
python3 -m unittest discover -s Doc/GameData/tools/Program -p 'test_game_params.py'
python3 Scripts/check_docs.py

echo '════ 1/5 数据管线导出 ════'
EXPORT_OUT=$(python3 Doc/GameData/tools/Program/data_converter.py)
echo "$EXPORT_OUT"
echo "$EXPORT_OUT" | grep -q 'FAIL=0' || { echo '✗ 导出门禁未过'; exit 1; }

echo '════ 2/5 dotnet build ════'
dotnet build Korlo.sln

echo '════ 3/5 dotnet test ════'
dotnet test Tests/KorloCore.Tests/KorloCore.Tests.csproj --no-build

run_demo() {
    local output
    if output=$(timeout 90 godot-mono --headless --fixed-fps 60 --path . --script res://Scripts/smoke.gd --quit-after 800 "$@" 2>&1); then
        echo "$output"
    else
        local status=$?
        echo "$output" >&2
        echo "✗ Godot 失败或超时（退出码 $status）" >&2
        return "$status"
    fi
    if echo "$output" | grep -Eq '(^ERROR:|SCRIPT ERROR:|Unhandled exception)'; then
        echo '✗ Godot 运行错误' >&2
        return 1
    fi
}

echo '════ 4/5 Demo 无头冒烟 ════'
DEMO_OUT=$(run_demo)
echo "$DEMO_OUT"
echo "$DEMO_OUT" | grep -q '\[Demo\] 伤害系统就绪' \
  || { echo '✗ 未见到就绪日志'; exit 1; }
echo "$DEMO_OUT" | grep -q '\[Pool\] 击杀' \
  || { echo '✗ 击杀/特效路径未覆盖'; exit 1; }

echo '════ 5/5 实体与初始化参数契约 ════'
PROBE_OUT=$(run_demo -- --actor-contract-probe)
echo "$PROBE_OUT"
echo "$PROBE_OUT" | grep -q '\[ActorContract\] PASS' \
  || { echo '✗ 实体契约探针未通过'; exit 1; }

echo "$PROBE_OUT" | grep -q '\[GameParams\] PASS' \
  || { echo '✗ 游戏参数初始化探针未通过'; exit 1; }

echo '════ 门禁全绿 ✔ ════'
