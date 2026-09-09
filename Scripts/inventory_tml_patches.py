# -*- coding: utf-8 -*-
"""
tML Patch / TML.cs 公开成员清单扫描器（只发现、不实现）。

Author: SaintCirno9

用法:
  uv run python Scripts/inventory_tml_patches.py
  uv run python Scripts/inventory_tml_patches.py --out-dir docs

扫描:
  - patches/tModLoader/Terraria/**/*.TML.cs  新增公开成员（源码级 API）
  - patches/tModLoader/Terraria/**/*.cs.patch 新增公开声明 + 方法体改动计数
对照:
  - TPML.Content 已有扩展/门面/兼容桥
  - GameSource 原版主类型（Player/Item/NPC 等）
产出:
  - TML_API_MANIFEST.csv  全量
  - TML_API_MANIFEST.md   汇总与待办候选
"""
from __future__ import annotations

import argparse
import csv
import os
import re
from collections import Counter, defaultdict
from pathlib import Path

SKIP_PATH_PARTS = (
    "/Localization/",
    "\\Localization\\",
    "/ModLoader/",
    "\\ModLoader\\",
    "/Social/",
    "\\Social\\",
)

TYPE_DECL_RE = re.compile(
    r"^\s*(?:public|internal|private|protected)?\s*"
    r"(?:(?:static|partial|abstract|sealed|readonly|unsafe)\s+)*"
    r"(?:class|struct|interface|enum|record)\s+([A-Za-z_][\w]*)"
)

MEMBER_START_RE = re.compile(
    r"^\s*(?P<access>public)\s+"
    r"(?P<mods>(?:(?:static|virtual|override|readonly|new|unsafe|ref|async|"
    r"extern|sealed|partial|required|abstract)\s+)*)"
    r"(?P<body>.+?)\s*$"
)

KEYWORDS = {
    "new",
    "this",
    "operator",
    "implicit",
    "explicit",
    "class",
    "struct",
    "interface",
    "enum",
    "where",
    "return",
}

THIS_PARAM_RE = re.compile(r"\(\s*this\s+([\w.]+)\s+")
METHOD_RE = re.compile(
    r"^(?P<ret>.+?)\s+(?P<name>[A-Za-z_][\w]*)\s*(?P<gens><[^<>]*>)?\s*\("
)
PROP_RE = re.compile(
    r"^(?:ref\s+)?(?P<ret>.+?)\s+(?P<name>[A-Za-z_][\w]*)\s*(?:\{|=>|;|=)"
)
EVENT_RE = re.compile(r"^event\s+")
SKIP_MEMBER_PREFIXES = (
    "class ",
    "struct ",
    "interface ",
    "enum ",
    "record ",
    "delegate ",
)

FRAMEWORK_TOKENS = (
    "DamageClass",
    "StatModifier",
    "ModBuff",
    "ModNPC",
    "ModProjectile",
    "ModGore",
    "ModDust",
    "GlobalItem",
    "GlobalNPC",
    "GlobalProjectile",
    "ModBiome",
    "HitModifiers",
    "HitInfo",
    "HurtInfo",
    "HurtModifiers",
    "IEntityWithGlobals",
    "SceneEffectLoader",
    "ExtraJump",
    "ModPrefix",
    "PrefixCategory",
    "TagCompound",
    "ModTile",
)

HIGH_VALUE_TYPES = {
    "Player",
    "Item",
    "NPC",
    "Projectile",
    "Recipe",
    "Utils",
    "Main",
    "WorldGen",
    "Tile",
    "UnifiedRandom",
    "Vector2",
    "Point",
    "Point16",
}

VANILLA_RELATIVE = {
    "Player": "Terraria/Player.cs",
    "Item": "Terraria/Item.cs",
    "NPC": "Terraria/NPC.cs",
    "Projectile": "Terraria/Projectile.cs",
    "Recipe": "Terraria/Recipe.cs",
    "Utils": "Terraria/Utils.cs",
    "Main": "Terraria/Main.cs",
    "WorldGen": "Terraria/WorldGen.cs",
    "Tile": "Terraria/Tile.cs",
}


def repo_root() -> Path:
    return Path(__file__).resolve().parent.parent


def should_skip(path: Path) -> bool:
    s = str(path)
    return any(p in s for p in SKIP_PATH_PARTS)


def strip_line_comment(line: str) -> str:
    if "//" not in line:
        return line
    in_str = False
    out = []
    i = 0
    while i < len(line):
        ch = line[i]
        if ch == '"' and (i == 0 or line[i - 1] != "\\"):
            in_str = not in_str
        if not in_str and ch == "/" and i + 1 < len(line) and line[i + 1] == "/":
            break
        out.append(ch)
        i += 1
    return "".join(out)


def classify_body(body: str) -> tuple[str, str, str]:
    """返回 (kind, name, signature_preview)。"""
    body = body.strip().rstrip("{").strip()
    if not body or body.startswith(SKIP_MEMBER_PREFIXES):
        return "", "", ""
    if body.startswith("this[") or body.startswith("this ["):
        return "indexer", "this[]", body[:120]
    if EVENT_RE.match(body):
        m = re.search(r"\b([A-Za-z_][\w]*)\s*(?:;|$)", body)
        return "event", (m.group(1) if m else "?"), body[:120]

    # `= new Type(` 会把字段初始化误判成方法名 Type / new
    eq_i = body.find("=")
    par_i = body.find("(")
    eq_before_paren = eq_i != -1 and (par_i == -1 or eq_i < par_i)

    method = METHOD_RE.match(body)
    if method and not eq_before_paren:
        name = method.group("name")
        if name not in KEYWORDS and not name.startswith("_"):
            return "method", name, body[:160]

    prop = PROP_RE.match(body)
    if prop:
        name = prop.group("name")
        if name in KEYWORDS or name.startswith("_"):
            return "", "", ""
        if eq_before_paren or (
            body.endswith(";") and "{" not in body and "=>" not in body and "(" not in body
        ):
            return "field", name, body[:120]
        return "property", name, body[:120]
    return "", "", ""


def iter_cs_lines(path: Path):
    text = path.read_text(encoding="utf-8", errors="replace")
    in_block = False
    for raw in text.splitlines():
        line = raw
        if in_block:
            if "*/" in line:
                line = line.split("*/", 1)[1]
                in_block = False
            else:
                continue
        while "/*" in line:
            pre, rest = line.split("/*", 1)
            if "*/" in rest:
                line = pre + rest.split("*/", 1)[1]
            else:
                line = pre
                in_block = True
                break
        yield strip_line_comment(line)


def parse_members_from_cs(path: Path, fallback_type: str) -> list[dict]:
    current_type = fallback_type
    brace_depth = 0
    type_depth = 0
    items = []
    pending = None
    pending_lines = []

    def flush():
        nonlocal pending, pending_lines
        if not pending:
            pending_lines = []
            return
        kind, name, sig = pending
        if not name or name == current_type:
            pending = None
            pending_lines = []
            return
        blob = " ".join(pending_lines)
        ext_type = None
        this_m = THIS_PARAM_RE.search(blob)
        if this_m:
            ext_type = this_m.group(1).split(".")[-1]
        deps = sorted({tok for tok in FRAMEWORK_TOKENS if tok in blob})
        is_static = " static " in (" " + pending_lines[0] + " ") or pending_lines[0].lstrip().startswith(
            "public static"
        ) or pending_lines[0].lstrip().startswith("internal static")
        items.append(
            {
                "type": ext_type or current_type,
                "member": name,
                "kind": kind,
                "signature": sig,
                "is_static": is_static and ext_type is None,
                "is_extension": bool(ext_type),
                "deps": deps,
                "source": str(path),
            }
        )
        pending = None
        pending_lines = []

    for line in iter_cs_lines(path):
        stripped = line.strip()
        if not stripped:
            if pending:
                pending_lines.append(stripped)
            continue

        tdecl = TYPE_DECL_RE.match(stripped)
        if tdecl and not stripped.startswith(("public event", "internal event")):
            current_type = tdecl.group(1)
            type_depth = brace_depth

        m = MEMBER_START_RE.match(line)
        if m and pending:
            flush()
        if m:
            kind, name, sig = classify_body(m.group("body"))
            if kind:
                pending = (kind, name, sig)
                pending_lines = [stripped]
                if stripped.endswith(";") or "=>" in stripped:
                    flush()
            continue

        if pending:
            pending_lines.append(stripped)
            if stripped.endswith(";") or (stripped.endswith("{") and len(pending_lines) > 1):
                flush()
                continue
            if len(pending_lines) > 12:
                flush()

        brace_depth += stripped.count("{") - stripped.count("}")
        if brace_depth <= type_depth:
            current_type = fallback_type

    if pending:
        flush()
    return items


def parse_patch_added_members(path: Path, fallback_type: str) -> list[dict]:
    items = []
    for raw in path.read_text(encoding="utf-8", errors="replace").splitlines():
        if not raw.startswith("+") or raw.startswith("+++"):
            continue
        line = raw[1:]
        m = MEMBER_START_RE.match(line)
        if not m:
            continue
        kind, name, sig = classify_body(m.group("body"))
        if not kind or name == fallback_type:
            continue
        blob = line
        ext_type = None
        this_m = THIS_PARAM_RE.search(blob)
        if this_m:
            ext_type = this_m.group(1).split(".")[-1]
        deps = sorted({tok for tok in FRAMEWORK_TOKENS if tok in blob})
        is_static = "static" in (m.group("mods") or "")
        items.append(
            {
                "type": ext_type or fallback_type,
                "member": name,
                "kind": kind,
                "signature": sig,
                "is_static": is_static and ext_type is None,
                "is_extension": bool(ext_type),
                "deps": deps,
                "source": str(path),
            }
        )
    return items


def count_patch_body_hunks(path: Path) -> int:
    hunks = 0
    has_minus = False
    added_public = False
    for raw in path.read_text(encoding="utf-8", errors="replace").splitlines():
        if raw.startswith("@@"):
            if has_minus and not added_public:
                hunks += 1
            has_minus = False
            added_public = False
            continue
        if raw.startswith("---") or raw.startswith("+++"):
            continue
        if raw.startswith("-"):
            has_minus = True
        elif raw.startswith("+") and MEMBER_START_RE.match(raw[1:]):
            added_public = True
    if has_minus and not added_public:
        hunks += 1
    return hunks


def type_from_filename(path: Path) -> str:
    name = path.name
    if name.endswith(".TML.cs"):
        return name[: -len(".TML.cs")]
    if name.endswith(".cs.patch"):
        return name[: -len(".cs.patch")]
    return path.stem


VANILLA_MEMBER_RE = re.compile(
    r"^\s*(?:public|private|internal|protected)\s+"
    r"(?:(?:static|virtual|override|readonly|new|unsafe|ref|async|"
    r"extern|sealed|partial|required|abstract)\s+)*"
    r"(?P<body>.+?)\s*$"
)


def parse_vanilla_names(path: Path, fallback_type: str) -> set[tuple[str, str]]:
    """原版成员名（含 private）。TPML Publicizer 已公开全部，仅改可见性不算缺口。"""
    found: set[tuple[str, str]] = set()
    stack: list[tuple[str, int]] = [(fallback_type, 0)]
    depth = 0
    for line in iter_cs_lines(path):
        stripped = line.strip()
        tdecl = TYPE_DECL_RE.match(stripped)
        if tdecl:
            stack.append((tdecl.group(1), depth))
        m = VANILLA_MEMBER_RE.match(line)
        if m:
            kind, name, _sig = classify_body(m.group("body"))
            if kind and name:
                found.add((stack[-1][0], name))
        depth += stripped.count("{") - stripped.count("}")
        while len(stack) > 1 and depth <= stack[-1][1]:
            stack.pop()
    return found


def index_vanilla(game_source: Path) -> set[tuple[str, str]]:
    found: set[tuple[str, str]] = set()
    terraria_dir = game_source / "Terraria"
    for type_name, rel in VANILLA_RELATIVE.items():
        path = game_source / rel
        if not path.is_file():
            alt = terraria_dir / Path(rel).name
            path = alt if alt.is_file() else path
        if not path.is_file():
            continue
        found |= parse_vanilla_names(path, type_name)
    utils = game_source / "Terraria" / "Utils.cs"
    if utils.is_file():
        found |= parse_vanilla_names(utils, "Utils")
    return found


def index_tpml(tpml_dir: Path) -> dict[tuple[str, str], str]:
    """(type, member) -> 来源文件。"""
    found: dict[tuple[str, str], str] = {}
    for path in tpml_dir.rglob("*.cs"):
        if "obj" in path.parts or "bin" in path.parts:
            continue
        fallback = path.stem
        for item in parse_members_from_cs(path, fallback):
            key = (item["type"], item["member"])
            rel = str(path)
            found[key] = rel
            # 兼容桥：Terraria.ModLoader 下的扩展同样算已有
            found[(item["type"].split(".")[-1], item["member"])] = rel
    return found


def suggest(item: dict, vanilla: set[tuple[str, str]], tpml: dict[tuple[str, str], str]) -> tuple[str, str, str]:
    key = (item["type"], item["member"])
    kind = item["kind"]
    deps = item["deps"]

    if key in tpml or (item["type"].split(".")[-1], item["member"]) in tpml:
        return "already_tpml", "已有，勿重复", "none"
    if key in vanilla:
        return "already_vanilla", "原版已有（含私有；Publicizer 已公开）", "none"

    if kind in ("property", "field", "event", "indexer"):
        return "missing", "扩展方法无法表达属性/字段/事件", "prepatcher"
    if any(tok in FRAMEWORK_TOKENS for tok in deps) or item["member"] in {
        "CountsAsClass",
        "DamageType",
        "GetDamage",
        "GetCritChance",
        "GetAttackSpeed",
        "GetArmorPenetration",
        "GetKnockback",
        "GetTotalDamage",
        "GetTotalCritChance",
        "GetTotalAttackSpeed",
        "GetTotalArmorPenetration",
        "GetTotalKnockback",
        "ResetDamageClassData",
    }:
        return "missing", "依赖 tML 框架类型（DamageClass/GlobalX/ModBiome 等）", "framework"
    if item["is_static"] and not item["is_extension"]:
        return "missing", "静态新增/重载：门面或同类型名 shim", "facade"
    if kind == "method":
        return "missing", "纯方法调用，可扩展方法承载", "extension"
    return "missing", "未分类", "review"


def collect_tml_items(patches_root: Path) -> list[dict]:
    items = []
    tml_dir = patches_root / "tModLoader" / "Terraria"
    if not tml_dir.is_dir():
        raise SystemExit(f"找不到 tML Terraria patches: {tml_dir}")

    for path in tml_dir.rglob("*.TML.cs"):
        if should_skip(path):
            continue
        items.extend(parse_members_from_cs(path, type_from_filename(path)))

    for path in tml_dir.rglob("*.cs.patch"):
        if should_skip(path):
            continue
        items.extend(parse_patch_added_members(path, type_from_filename(path)))
    return items


def dedupe(items: list[dict]) -> list[dict]:
    best: dict[tuple[str, str, str], dict] = {}
    for item in items:
        key = (item["type"], item["member"], item["kind"])
        prev = best.get(key)
        if prev is None:
            best[key] = item
            continue
        # 优先保留 TML.cs（签名更完整）
        if prev["source"].endswith(".cs.patch") and item["source"].endswith(".TML.cs"):
            best[key] = item
        elif len(item.get("deps") or []) > len(prev.get("deps") or []):
            best[key] = item
    return list(best.values())


def write_csv(path: Path, rows: list[dict]) -> None:
    fields = [
        "type",
        "member",
        "kind",
        "status",
        "suggested",
        "notes",
        "is_static",
        "is_extension",
        "deps",
        "signature",
        "source",
    ]
    with path.open("w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=fields)
        w.writeheader()
        for row in rows:
            w.writerow(row)


def write_md(path: Path, rows: list[dict], body_hunks: dict[str, int], stats: dict) -> None:
    by_status = Counter(r["status"] for r in rows)
    by_suggested = Counter(r["suggested"] for r in rows if r["status"] == "missing")
    by_kind = Counter(r["kind"] for r in rows)

    ext = [
        r
        for r in rows
        if r["status"] == "missing" and r["suggested"] == "extension" and r["type"] in HIGH_VALUE_TYPES
    ]
    props = [
        r
        for r in rows
        if r["status"] == "missing" and r["suggested"] == "prepatcher" and r["type"] in HIGH_VALUE_TYPES
    ]
    framework = [
        r
        for r in rows
        if r["status"] == "missing" and r["suggested"] == "framework" and r["type"] in HIGH_VALUE_TYPES
    ]

    def table(rs, limit=40):
        lines = [
            "| 类型 | 成员 | 形态 | 说明 |",
            "| :--- | :--- | :--- | :--- |",
        ]
        for r in rs[:limit]:
            lines.append(f"| `{r['type']}` | `{r['member']}` | {r['kind']} | {r['notes']} |")
        if len(rs) > limit:
            lines.append(f"| … | {len(rs) - limit} 条见 CSV | | |")
        return "\n".join(lines)

    top_body = sorted(body_hunks.items(), key=lambda kv: -kv[1])[:20]
    body_lines = "\n".join(f"| `{name}` | {n} |" for name, n in top_body)

    md = f"""# tML → TPML API Manifest

> 由 `Scripts/inventory_tml_patches.py` 自动生成。只做差异发现，不实现。
> 作者: SaintCirno9

## 汇总

| 指标 | 数量 |
| :--- | ---: |
| 去重后公开成员 | {len(rows)} |
| 原版已有 | {by_status.get('already_vanilla', 0)} |
| TPML 已有 | {by_status.get('already_tpml', 0)} |
| 仍缺 | {by_status.get('missing', 0)} |
| 方法体改动 hunk（非新增声明） | {stats.get('body_hunks', 0)} |

### 形态分布

| kind | 数量 |
| :--- | ---: |
{chr(10).join(f'| {k} | {n} |' for k, n in by_kind.most_common())}

### 仍缺成员的建议手段

| suggested | 数量 |
| :--- | ---: |
{chr(10).join(f'| {k} | {n} |' for k, n in by_suggested.most_common())}

## 扩展方法候选（高频类型，零框架依赖）

下一步若补 API，只从这里挑，不要按 patch 数量扫。

{table(sorted(ext, key=lambda r: (r['type'], r['member'])))}

## 属性/字段候选（必须 Prepatcher，扩展方法做不到）

{table(sorted(props, key=lambda r: (r['type'], r['member'])))}

## 框架依赖（DamageClass / GlobalX / ModBiome…）— 不要塞进扩展层

{table(sorted(framework, key=lambda r: (r['type'], r['member'])), limit=30)}

## 方法体改动最多的 vanilla 文件（类别 4，需按模组 triage）

| 文件 | 疑似改体 hunk |
| :--- | ---: |
{body_lines}

处理策略见 `TML_PATCH_EXTENSION_ARCHITECTURE.md` §5：先问模组是否依赖，入口/出口用 `On_`，中间改逻辑才 `IL_`/Cecil。
"""
    path.write_text(md, encoding="utf-8")


def main() -> int:
    root = repo_root()
    parser = argparse.ArgumentParser(description="扫描 tML patch 公开 API 与 TPML 缺口")
    tpml_candidates = [
        root / "tPlainModLoader" / "tPlainModLoader" / "Content",
        root / "tPlainModLoader" / "tPlainModLoader" / "TPML.Content",
        root / "tPlainModLoader" / "Content",
        root / "tPlainModLoader" / "TPML.Content",
    ]
    default_tpml = next((c for c in tpml_candidates if c.is_dir()), tpml_candidates[0])

    default_out = root / "docs" / "tPlainModLoader" if (root / "docs" / "tPlainModLoader").is_dir() else root / "docs"

    parser.add_argument(
        "--patches-dir",
        default=str(root / "TModSource" / "tModLoader" / "patches"),
    )
    parser.add_argument(
        "--tpml-dir",
        default=str(default_tpml),
    )
    parser.add_argument(
        "--game-source",
        default=str(root / "GameSource" / "Terraria"),
    )
    parser.add_argument(
        "--out-dir",
        default=str(default_out),
    )
    args = parser.parse_args()

    patches = Path(args.patches_dir)
    tpml = Path(args.tpml_dir)
    game = Path(args.game_source)
    out_dir = Path(args.out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)

    raw = collect_tml_items(patches)
    items = dedupe(raw)
    vanilla = index_vanilla(game) if game.is_dir() else set()
    tpml_idx = index_tpml(tpml) if tpml.is_dir() else {}

    rows = []
    for item in sorted(items, key=lambda x: (x["type"], x["kind"], x["member"])):
        status, notes, suggested = suggest(item, vanilla, tpml_idx)
        src = item["source"]
        try:
            src = str(Path(src).relative_to(root))
        except ValueError:
            pass
        rows.append(
            {
                "type": item["type"],
                "member": item["member"],
                "kind": item["kind"],
                "status": status,
                "suggested": suggested,
                "notes": notes,
                "is_static": item["is_static"],
                "is_extension": item["is_extension"],
                "deps": ";".join(item["deps"]),
                "signature": item["signature"],
                "source": src,
            }
        )

    body_hunks: dict[str, int] = {}
    tml_terraria = patches / "tModLoader" / "Terraria"
    total_hunks = 0
    if tml_terraria.is_dir():
        for path in tml_terraria.rglob("*.cs.patch"):
            if should_skip(path):
                continue
            n = count_patch_body_hunks(path)
            if n:
                body_hunks[path.name] = n
                total_hunks += n

    write_csv(out_dir / "TML_API_MANIFEST.csv", rows)
    write_md(
        out_dir / "TML_API_MANIFEST.md",
        rows,
        body_hunks,
        {"body_hunks": total_hunks},
    )

    missing = sum(1 for r in rows if r["status"] == "missing")
    print(f"成员 {len(rows)}（原始 {len(raw)}）  已有vanilla={sum(1 for r in rows if r['status']=='already_vanilla')}  已有TPML={sum(1 for r in rows if r['status']=='already_tpml')}  仍缺={missing}  改体hunk={total_hunks}")
    print(f"写出 {out_dir / 'TML_API_MANIFEST.csv'}")
    print(f"写出 {out_dir / 'TML_API_MANIFEST.md'}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
