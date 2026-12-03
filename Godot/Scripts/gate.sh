#!/usr/bin/env bash
# Bash 便捷入口；门禁逻辑统一由跨平台 Python 实现。
exec python3 "$(dirname "$0")/gate.py" "$@"
