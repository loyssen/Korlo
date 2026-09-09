#!/usr/bin/env bash
# Korlo 程序侧门禁：构建 + 单元测试 + 数据管线导出 + Demo 无头冒烟（全绿才可提交）
set -euo pipefail
cd "$(dirname "$0")/.."

echo '════ 1/4 dotnet build ════'
dotnet build Korlo.sln

echo '════ 2/4 dotnet test ════'
dotnet test Tests/KorloCore.Tests/KorloCore.Tests.csproj --no-build

echo '════ 3/4 数据管线导出 ════'
EXPORT_OUT=$(python3 Doc/GameData/tools/Program/data_converter.py | tail -3)
echo "$EXPORT_OUT"
echo "$EXPORT_OUT" | grep -q 'FAIL=0' || { echo '✗ 导出门禁未过（FAIL≠0）'; exit 1; }

echo '════ 4/4 Demo 无头冒烟 ════'
DEMO_OUT=$(timeout 90 godot-mono --headless --fixed-fps 60 --path . --quit-after 800 2>&1 || true)
echo "$DEMO_OUT" | grep -q '\[Demo\] 伤害系统就绪' \
  || { echo '✗ Demo 冒烟未过（未见到就绪日志）'; echo "$DEMO_OUT" | tail -10; exit 1; }
echo "$DEMO_OUT" | grep -q '\[Pool\] 击杀' \
  || { echo '✗ Demo 冒烟未过（击杀/特效路径未覆盖）'; echo "$DEMO_OUT" | tail -10; exit 1; }
echo "$DEMO_OUT" | grep '\[Demo\] 伤害系统就绪'

echo '════ 门禁全绿 ✔ ════'
