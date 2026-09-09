# -*- coding: utf-8 -*-
"""
原版 Terraria 定长数组审计与模组越界风险扫描器。

Author: SaintCirno9

功能:
  遍历 GameSource/Terraria/ 反编译源码，提取所有定长数组初始化点：
  1. *ID.Count 绑定的高危数组（如 ownedProjectileCounts, adjTile, buffImmune 等）
  2. *ID.Sets 静态配置集合数组
  3. 实体/槽位上限绑定的定长数组（如 maxPlayers, maxNPCs, maxProjectiles, maxBuffs 等）
  4. 魔数常数定长数组

用法:
  uv run python Scripts/audit_vanilla_fixed_arrays.py
  uv run python Scripts/audit_vanilla_fixed_arrays.py --source GameSource/Terraria --out docs
"""
from __future__ import annotations

import argparse
import csv
import os
import re
from collections import Counter, defaultdict
from dataclasses import dataclass
from pathlib import Path
from typing import List, Optional


@dataclass
class ArrayRecord:
    file_path: str
    line_number: int
    root_host: str
    full_host: str
    member_name: str
    array_type: str
    dimension_expr: str
    category: str
    id_family: str
    risk_level: str
    modifiers: str
    raw_snippet: str
    fix_status: str


# 匹配 C# 类型声明以追踪宿主类型
CLASS_DECL_RE = re.compile(
    r"^\s*(?:public|internal|private|protected)?\s*"
    r"(?:(?:static|partial|abstract|sealed|readonly|unsafe)\s+)*"
    r"(?:class|struct|interface|record)\s+([A-Za-z_][\w]*)"
)

# 匹配数组初始化语法: = new Type[Dim1, Dim2...]
ARRAY_NEW_RE = re.compile(
    r"(?:(?P<decl>(?:public|internal|private|protected|static|readonly|volatile|unsafe)\s+[\w\<\>\[\],\.\s]+?)\s+)?"
    r"(?P<var_name>[A-Za-z_][\w]*)\s*=\s*new\s+"
    r"(?P<elem_type>[A-Za-z_][\w\<\>\.]*)\s*"
    r"\[(?P<dims>[^\]]+)\]",
    re.MULTILINE,
)

# 仅匹配 new Type[Dim] 的通用构造
GENERIC_NEW_ARRAY_RE = re.compile(
    r"new\s+(?P<elem_type>[A-Za-z_][\w\<\>\.]*)\s*\[(?P<dims>[^\]]+)\]"
)

# ID 家族识别模式
ID_FAMILY_PATTERNS = [
    (r"ProjectileID", "ProjectileID"),
    (r"ItemID", "ItemID"),
    (r"TileID", "TileID"),
    (r"NPCID", "NPCID"),
    (r"BuffID", "BuffID"),
    (r"WallID", "WallID"),
    (r"MountID", "MountID"),
    (r"PrefixID", "PrefixID"),
    (r"TorchID", "TorchID"),
    (r"LiquidID", "LiquidID"),
    (r"PlayerItemSlotID", "PlayerItemSlotID"),
    (r"PlayerTeamID", "PlayerTeamID"),
    (r"ImmunityCooldownID", "ImmunityCooldownID"),
    (r"MessageID", "MessageID"),
    (r"EmoteID", "EmoteID"),
    (r"GoreID", "GoreID"),
    (r"DustID", "DustID"),
    (r"PaintID", "PaintID"),
]

# 实体上限识别模式
ENTITY_CAP_PATTERNS = [
    r"maxPlayers",
    r"maxNPCs",
    r"maxProjectiles",
    r"maxItems",
    r"maxInventory",
    r"maxBuffs",
    r"MaxGores",
    r"MaxDust",
]

# 已知在 TPML 中修复或接管的状态映射
KNOWN_FIXES = {
    ("Player", "ownedProjectileCounts"): "★ 已在 PlayerLoader 动态扩容修复 (本次事故)",
    ("Player", "adjTile"): "★ 已在 PlayerLoader 动态扩容修复",
    ("SceneMetrics", "_tileCounts"): "★ 已在 TileLoader 动态扩容修复",
    ("Player", "buffImmune"): "高危候选: 模组 Buff 免疫越界",
    ("Player", "npcTypeNoAggro"): "高危候选: 隐形/和平药水模组 NPC 判定",
    ("NPC", "buffImmune"): "高危候选: NPC 模组 Buff 免疫越界",
    ("Main", "townNPCCanSpawn"): "高危候选: 模组城镇 NPC 入住越界",
    ("Main", "pvpBuff"): "高危候选: 模组 Buff 属性判定",
    ("Main", "debuff"): "高危候选: 模组 Buff 减益判定",
    ("Main", "persistentBuff"): "高危候选: 模组 Buff 死亡保留判定",
    ("Main", "buffNoSave"): "高危候选: 模组 Buff 存档保留判定",
    ("Main", "projHostile"): "高危候选: 模组弹幕敌对属性",
    ("Main", "projHook"): "高危候选: 模组钩爪弹幕属性",
    ("SceneMetrics", "ClosestNPCPosition"): "高危候选: 场景 NPC 距离判定",
}


def classify_array(root_host: str, full_host: str, dims: str, raw_line: str) -> tuple[str, str, str]:
    """
    分类并评估风险等级。
    返回: (category, id_family, risk_level)
    """
    dims_clean = dims.strip()

    # 1. 检查是否为 ID 家族
    for pat, name in ID_FAMILY_PATTERNS:
        if re.search(r"\b" + pat + r"\b", dims_clean) or re.search(r"\b" + pat + r"\b", raw_line):
            if ".Sets" in full_host or full_host.endswith("Sets") or "Sets." in raw_line:
                return "SETS_ARRAY", name, "SETS"
            if "Count" in dims_clean:
                # 宿主是核心运行实体或主类型
                if root_host in ("Player", "NPC", "Main", "SceneMetrics", "Projectile", "Recipe", "WorldGen", "Item"):
                    return "ID_COUNT", name, "CRITICAL"
                return "ID_COUNT", name, "HIGH"
            return "ID_OTHER", name, "MEDIUM"

    # 2. 检查是否为实体/槽位上限
    for pat in ENTITY_CAP_PATTERNS:
        if re.search(r"\b" + pat + r"\b", dims_clean) or re.search(r"\b" + pat + r"\b", raw_line):
            return "ENTITY_BOUND", "EntityCap", "SLOT"

    # 3. 检查是否纯数字魔数
    if dims_clean.isdigit():
        val = int(dims_clean)
        if val >= 500:
            return "MAGIC_LARGE", "None", "MEDIUM"
        return "MAGIC_SMALL", "None", "LOW"

    # 4. 其他常量表达式
    return "EXPRESSION", "None", "LOW"


def scan_file(file_path: Path, base_dir: Path) -> List[ArrayRecord]:
    rel_path = file_path.relative_to(base_dir).as_posix()
    records: List[ArrayRecord] = []

    try:
        content = file_path.read_text(encoding="utf-8", errors="replace")
    except Exception:
        return records

    lines = content.splitlines()
    # 栈存储结构: (class_name, brace_depth)
    type_stack: List[tuple[str, int]] = []
    brace_depth = 0

    file_stem = file_path.stem

    for idx, line in enumerate(lines, start=1):
        line_strip = line.strip()
        if not line_strip or line_strip.startswith("//") or line_strip.startswith("/*"):
            continue

        # 跟踪大括号进出
        # 简单统计本行左右花括号（忽略字符串内部，满足绝大部分 C# 源码结构）
        line_no_str = re.sub(r'".*?"', '', line_strip)
        opens = line_no_str.count('{')
        closes = line_no_str.count('}')

        # 检查类/结构体声明
        class_match = CLASS_DECL_RE.match(line)
        if class_match:
            c_name = class_match.group(1)
            # 记录当前类名与其开始时的 brace_depth
            type_stack.append((c_name, brace_depth))

        brace_depth += opens - closes
        # 若大括号回缩到某个类所在的层级以下，则将该类及之后进栈的类弹出
        while type_stack and brace_depth <= type_stack[-1][1]:
            type_stack.pop()

        # 确定当前宿主类型名
        if type_stack:
            root_host = type_stack[0][0]
            full_host = ".".join(item[0] for item in type_stack)
        else:
            root_host = file_stem
            full_host = file_stem

        # 扫描是否包含 new Type[...]
        if "new " in line_strip and "[" in line_strip and "]" in line_strip:
            if "[0]" in line_strip:
                continue

            # 尝试提取字段变量名和维度
            for match in ARRAY_NEW_RE.finditer(line):
                var_name = match.group("var_name")
                elem_type = match.group("elem_type")
                dims = match.group("dims").strip()
                decl = match.group("decl") or ""

                cat, id_fam, risk = classify_array(root_host, full_host, dims, line)
                fix_status = KNOWN_FIXES.get((root_host, var_name), "")

                records.append(
                    ArrayRecord(
                        file_path=rel_path,
                        line_number=idx,
                        root_host=root_host,
                        full_host=full_host,
                        member_name=var_name,
                        array_type=f"{elem_type}[]",
                        dimension_expr=dims,
                        category=cat,
                        id_family=id_fam,
                        risk_level=risk,
                        modifiers=decl.strip(),
                        raw_snippet=line_strip[:120],
                        fix_status=fix_status,
                    )
                )

            # 降级通过通用正则抓取局部数组或属性分配
            if not any(r.line_number == idx for r in records):
                for match in GENERIC_NEW_ARRAY_RE.finditer(line):
                    elem_type = match.group("elem_type")
                    dims = match.group("dims").strip()
                    if dims == "0":
                        continue

                    left_side = line_strip.split("=")[0].strip() if "=" in line_strip else ""
                    var_name = left_side.split()[-1] if left_side else "unnamed"
                    var_name = re.sub(r"[^\w]", "", var_name) or "unnamed"

                    cat, id_fam, risk = classify_array(root_host, full_host, dims, line)
                    fix_status = KNOWN_FIXES.get((root_host, var_name), "")

                    records.append(
                        ArrayRecord(
                            file_path=rel_path,
                            line_number=idx,
                            root_host=root_host,
                            full_host=full_host,
                            member_name=var_name,
                            array_type=f"{elem_type}[]",
                            dimension_expr=dims,
                            category=cat,
                            id_family=id_fam,
                            risk_level=risk,
                            modifiers="local/assigned",
                            raw_snippet=line_strip[:120],
                            fix_status=fix_status,
                        )
                    )

    return records


def generate_markdown_report(records: List[ArrayRecord], out_md: Path, out_csv: Path) -> None:
    total = len(records)
    cat_counts = Counter(r.category for r in records)
    risk_counts = Counter(r.risk_level for r in records)
    id_counts = Counter(r.id_family for r in records if r.id_family != "None")

    critical_records = [r for r in records if r.risk_level == "CRITICAL"]
    high_records = [r for r in records if r.risk_level == "HIGH"]

    lines: List[str] = []
    lines.append("# 原版 Terraria 定长数组审计清单与模组越界防爆参考")
    lines.append("")
    lines.append("> **文档定位**：本文件由 `Scripts/audit_vanilla_fixed_arrays.py` 自动化全量扫描 `GameSource/Terraria/` 生成，用于检索原版中所有依赖 `*ID.Count`、实体上限或魔数大小初始化的定长数组，指导 TPML 核心框架与模组动态扩容，防止发生静默截断异常（`IndexOutOfRangeException`）。")
    lines.append("")
    lines.append(f"- **扫描产物生成时间**: 2026-09-03")
    lines.append(f"- **捕获定长数组初始化总数**: `{total}` 处")
    lines.append(f"- **完整结构化数据源**: [`VANILLA_FIXED_ARRAYS_AUDIT.csv`]({out_csv.name})")
    lines.append("")

    lines.append("## 1. 风险全景概览")
    lines.append("")
    lines.append("| 风险等级 | 判定依据 | 计数 | 处置策略 |")
    lines.append("| :--- | :--- | :---: | :--- |")
    lines.append(f"| `CRITICAL` | `Player` / `NPC` / `Main` / `SceneMetrics` 等核心运行实体中以 `*ID.Count` 为容量的实例/静态数组 | **{risk_counts['CRITICAL']}** | **框架核心必须动态扩容**（在 Loader 或 Hook 处巡检扩容，否则模组 ID 必导致更新循环腰斩崩溃） |")
    lines.append(f"| `HIGH` | 其它业务类中以 `*ID.Count` 初始化的数组（如 `Lang` 缓存、`MapHelper` 查找表等） | **{risk_counts['HIGH']}** | 视调用频率挂载扩容或访问边界防御 |")
    lines.append(f"| `SETS` | `*ID.Sets` 类静态配置布尔/属性数组 | **{risk_counts['SETS']}** | 由 TPML 公用工具 `ArrayResizer.ResizeSets` 在启动期全量递归扩容覆盖 |")
    lines.append(f"| `SLOT` | 基于背包、Buff、实体总数等固定上限初始化的数组（如 58 槽、22 Buff） | **{risk_counts['SLOT']}** | 维持原版结构，通过 Sidecar 伴随存档与虚拟扩展槽位管理 |")
    lines.append(f"| `MEDIUM/LOW` | 静态魔数或局部临时大数组 | **{risk_counts['MEDIUM'] + risk_counts['LOW']}** | 参考查验，绝大多数无需干预 |")
    lines.append("")

    lines.append("## 2. ID 家族分布速查（涉及模组新增内容）")
    lines.append("")
    lines.append("| ID 体系家族 | 出现频次 | 模组常见扩展场景 | 对应 TPML Loader |")
    lines.append("| :--- | :---: | :--- | :--- |")
    for fam, cnt in id_counts.most_common():
        loader_name = f"{fam.replace('ID', '')}Loader"
        lines.append(f"| `{fam}` | **{cnt}** | 模组新增 `{fam.replace('ID', '')}` 实例 | `{loader_name}` |")
    lines.append("")

    lines.append("## 3. `CRITICAL` 绝密高危清单（重点防御对象）")
    lines.append("")
    lines.append("以下数组直接运行在原版核心更新管线中。若模组 ID 超过原版上限，直接导致游戏静默吞掉异常或主循环截断：")
    lines.append("")
    lines.append("| 宿主类 | 字段 / 变量名 | 数组类型 | 容量表达式 | 文件位置 | 已知防御状态 / 风险指引 |")
    lines.append("| :--- | :--- | :--- | :--- | :--- | :--- |")
    for r in sorted(critical_records, key=lambda x: (x.root_host, x.member_name)):
        loc = f"[`{r.file_path}:{r.line_number}`](file:///{Path(r.file_path).as_posix()}#L{r.line_number})"
        status = r.fix_status if r.fix_status else "待排查"
        lines.append(f"| `{r.root_host}` | `{r.member_name}` | `{r.array_type}` | `{r.dimension_expr}` | {loc} | {status} |")
    lines.append("")

    lines.append("## 4. `HIGH` 高危清单（业务与缓存层）")
    lines.append("")
    lines.append("| 宿主类 | 字段 / 变量名 | 数组类型 | 容量表达式 | 文件位置 |")
    lines.append("| :--- | :--- | :--- | :--- | :--- |")
    for r in sorted(high_records, key=lambda x: (x.root_host, x.member_name))[:60]:
        loc = f"[`{r.file_path}:{r.line_number}`](file:///{Path(r.file_path).as_posix()}#L{r.line_number})"
        lines.append(f"| `{r.root_host}` | `{r.member_name}` | `{r.array_type}` | `{r.dimension_expr}` | {loc} |")
    if len(high_records) > 60:
        lines.append(f"| ... | 另有 {len(high_records) - 60} 处未在此展示，请直接查阅 CSV 全量表 | | | |")
    lines.append("")

    lines.append("## 5. 模组开发者与 TPML 架构防爆准则")
    lines.append("")
    lines.append("1. **严禁盲目直接使用原版定长数组**：访问 `Player.ownedProjectileCounts`、`Player.buffImmune`、`Player.adjTile`、`NPC.buffImmune` 等数组时，必须确保容量已经包含模组自定义 ID；")
    lines.append("2. **核心 Loader 扩容范式**：在各实体的更新前夕或重置前夕（如 `ResetEffects`、`Update`），通过 `EnsureCapacity` 进行倍增拷贝扩容；")
    lines.append("3. **Sets 扩容规范**：统一调用 `TPML.Content.ArrayResizer.ResizeSets(...)`，严禁私自反射遍历扩容；")
    lines.append("4. **主循环异常守门员**：在 `PlayerLoader.Hook_Update` 等生命周期门面处包裹 `try ... catch`，防止原版静默吞掉异常导致雪崩。")

    out_md.write_text("\n".join(lines), encoding="utf-8")


def generate_csv_report(records: List[ArrayRecord], out_csv: Path) -> None:
    headers = [
        "Category",
        "RiskLevel",
        "IDFamily",
        "RootHost",
        "FullHost",
        "MemberName",
        "ArrayType",
        "DimensionExpr",
        "Modifiers",
        "FilePath",
        "LineNumber",
        "FixStatus",
        "RawSnippet",
    ]
    with open(out_csv, "w", encoding="utf-8", newline="") as f:
        writer = csv.writer(f)
        writer.writerow(headers)
        for r in records:
            writer.writerow(
                [
                    r.category,
                    r.risk_level,
                    r.id_family,
                    r.root_host,
                    r.full_host,
                    r.member_name,
                    r.array_type,
                    r.dimension_expr,
                    r.modifiers,
                    r.file_path,
                    r.line_number,
                    r.fix_status,
                    r.raw_snippet,
                ]
            )


def main():
    repo_root = Path(__file__).resolve().parent.parent
    default_out = "docs/tPlainModLoader" if (repo_root / "docs" / "tPlainModLoader").is_dir() else "docs"

    parser = argparse.ArgumentParser(description="扫描原版 Terraria 定长数组并生成审计参考资料")
    parser.add_argument("--source", default="GameSource/Terraria", help="原版源码根路径")
    parser.add_argument("--out", default=default_out, help="报告输出目录")
    args = parser.parse_args()

    source_dir = repo_root / args.source
    out_dir = repo_root / args.out
    out_dir.mkdir(parents=True, exist_ok=True)

    if not source_dir.exists():
        print(f"[Error] 未找到源码目录: {source_dir}")
        return

    print(f"==================================================")
    print(f"  原版 Terraria 定长数组审计扫描器")
    print(f"==================================================")
    print(f"[扫描目录]: {source_dir}")
    print(f"[输出目录]: {out_dir}")

    cs_files = list(source_dir.rglob("*.cs"))
    print(f"[文件发现]: 发现 {len(cs_files)} 个 C# 源码文件，正在执行深度扫描...")

    all_records: List[ArrayRecord] = []
    for cs_file in cs_files:
        records = scan_file(cs_file, repo_root)
        all_records.extend(records)

    print(f"[扫描完成]: 捕获 {len(all_records)} 处定长数组声明/初始化点！")

    out_csv = out_dir / "VANILLA_FIXED_ARRAYS_AUDIT.csv"
    out_md = out_dir / "VANILLA_FIXED_ARRAYS_AUDIT.md"

    generate_csv_report(all_records, out_csv)
    generate_markdown_report(all_records, out_md, out_csv)

    print(f"--------------------------------------------------")
    print(f"★ 审计参考文档已生成:")
    print(f"  - Markdown 综述: {out_md}")
    print(f"  - CSV 全量数据表: {out_csv}")
    print(f"--------------------------------------------------")

    crit_count = sum(1 for r in all_records if r.risk_level == "CRITICAL")
    high_count = sum(1 for r in all_records if r.risk_level == "HIGH")
    sets_count = sum(1 for r in all_records if r.risk_level == "SETS")
    print(f"[风险摘要]: CRITICAL={crit_count} 处, HIGH={high_count} 处, SETS={sets_count} 处")


if __name__ == "__main__":
    main()
