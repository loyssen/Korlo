# GameData AGENTS — 数据管线域规范

This domain owns the DuoWei editable source, conversion tools, and generated artifacts.
The sole conversion authority is [[转换规则]] (field syntax, type inference, enums, table classification, validation, and configuration). The human-facing planner guide is [[README]].

## Ownership and execution

- `.duowei` files in `DuoWei/` are the sole editable data source. Change source tables, then regenerate.
- JSON under `GameData/` and generated C# under `Godot/Game/Data/{Actor,Core,Data,Enum,Event}` are outputs; never patch them manually.
- Require `FAIL=0` before reporting a successful export. Commit task-owned generated artifacts with their source changes.
- Preserve the two-stage workflow: planners author tables; the lead engineer defines converter adaptation against the conversion authority.
- Preserve Chinese field names, table identifiers, enum values, and units. English agent instructions do not authorize schema renaming or numeric reinterpretation.

## Required reading before work in this domain

1. [[转换规则]] — syntax, inference, classification, configuration, and validation.
2. [[README]] — tools, editor workflow, and troubleshooting.
