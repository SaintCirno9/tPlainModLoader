# -*- coding: utf-8 -*-
"""
Terraria & tModLoader 源码反编译与 API 导出工具
Author: SaintCirno9
"""
import argparse
import os
import shutil
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import Path


def find_repo_root() -> Path:
    """获取仓库根目录"""
    return Path(__file__).resolve().parent.parent


def ensure_junction(junction_path: Path, target_path: Path) -> bool:
    """确保目录联接存在且有效；若为悬空坏联接则自动清理重建"""
    if not target_path.is_dir():
        return False
    # 若存在且已是有效目录
    if junction_path.is_dir() and junction_path.exists():
        return True
    # 检查是否为悬空/损坏的 Junction 或软链接
    try:
        if os.path.isjunction(junction_path) or os.path.islink(junction_path):
            os.rmdir(junction_path)
    except OSError:
        pass
    if not junction_path.exists():
        try:
            res = subprocess.run(
                ["pwsh", "-NoProfile", "-Command", f"New-Item -ItemType Junction -Path '{junction_path}' -Target '{target_path}'"],
                capture_output=True,
                text=True
            )
            return res.returncode == 0
        except Exception:
            return False
    return True


def parse_directory_build_props(repo_root: Path) -> dict:
    """从 Directory.Build.props / .user 或示例文件解析路径配置（支持单仓与跨工作区查找）"""
    config = {}
    props_paths = [
        repo_root / "Directory.Build.props.user",
        repo_root / "Directory.Build.props",
        repo_root / "Directory.Build.props.user.example",
        repo_root / "Directory.Build.props.example",
        repo_root.parent / "Cirno9TerrariaPlainMods" / "Directory.Build.props.user",
        repo_root.parent / "Cirno9TerrariaPlainMods" / "Directory.Build.props",
        repo_root.parent / "Cirno9TerrariaPlainMods" / "Directory.Build.props.user.example",
        repo_root.parent / "Cirno9TerrariaPlainMods" / "Directory.Build.props.example",
        repo_root.parent / "tPlainModLoader" / "Directory.Build.props.user",
        repo_root.parent / "tPlainModLoader" / "Directory.Build.props",
        repo_root.parent / "tPlainModLoader" / "Directory.Build.props.user.example",
        repo_root.parent / "tPlainModLoader" / "Directory.Build.props.example",
        repo_root.parent / "Cirno9TerrariaMods" / "Directory.Build.props.user",
        repo_root.parent / "Cirno9TerrariaMods" / "Directory.Build.props",
    ]
    
    for props_path in props_paths:
        if not props_path.is_file():
            continue
        try:
            tree = ET.parse(props_path)
            root = tree.getroot()
            for elem in root.iter():
                tag = elem.tag.split("}")[-1]  # 去除 XML 命名空间
                if tag in ("TerrariaDir", "TModLoaderDir", "TerrariaModsDir", "TMLVersion"):
                    if elem.text and tag not in config:
                        config[tag] = elem.text.strip()
        except Exception as e:
            print(f"[Warn] 解析 {props_path.name} 失败: {e}", file=sys.stderr)
            
    return config


def check_ilspycmd() -> bool:
    """检查 ilspycmd 是否可用"""
    return shutil.which("ilspycmd") is not None


def decompile_assembly(assembly_path: Path, output_dir: Path, description: str) -> bool:
    """调用 ilspycmd 反编译目标程序集为完整 C# 项目"""
    if not assembly_path.is_file():
        print(f"[Error] 未找到目标程序集: {assembly_path}", file=sys.stderr)
        return False

    output_dir.mkdir(parents=True, exist_ok=True)
    print(f"==================================================")
    print(f"正在反编译 {description}:")
    print(f"  源文件: {assembly_path}")
    print(f"  输出目录: {output_dir}")
    print(f"==================================================")

    cmd = [
        "ilspycmd",
        "-p",  # 创建完整项目 (.csproj)
        "-o", str(output_dir),
        str(assembly_path)
    ]

    try:
        proc = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8")
        if proc.returncode != 0:
            print(f"[Error] 反编译失败 (退出码 {proc.returncode}):\n{proc.stderr}", file=sys.stderr)
            return False
            
        # 统计反编译结果
        cs_files = list(output_dir.rglob("*.cs"))
        print(f"[Success] {description} 反编译完成！共生成 {len(cs_files)} 个 C# 源文件。")
        return True
    except Exception as e:
        print(f"[Error] 执行 ilspycmd 时发生异常: {e}", file=sys.stderr)
        return False


def main():
    parser = argparse.ArgumentParser(description="Terraria & tModLoader 游戏源码/API 一键反编译工具")
    parser.add_argument(
        "--target",
        choices=["terraria", "tmodloader", "all"],
        default="terraria",
        help="反编译目标：terraria (原版 Terraria, 默认), tmodloader (tModLoader), all (原版与 tModLoader)"
    )
    parser.add_argument(
        "--output-dir",
        "-o",
        default="",
        help="自定义输出根目录 (默认为仓库根目录下的 GameSource/)"
    )
    parser.add_argument(
        "--terraria-dir",
        default="",
        help="Terraria 安装目录 (默认读取 Directory.Build.props 或 Steam 默认路径)"
    )
    parser.add_argument(
        "--tmodloader-dir",
        default="",
        help="tModLoader 安装目录 (默认读取 Directory.Build.props 或 Steam 默认路径)"
    )

    args = parser.parse_args()
    repo_root = find_repo_root()
    config = parse_directory_build_props(repo_root)

    # 确定输出根目录
    if args.output_dir:
        base_output_dir = Path(args.output_dir).resolve()
    else:
        # 若在 Cirno9TerrariaPlainMods / tPlainModLoader 工作区，物理目录保持在 Cirno9TerrariaMods，通过 Junction 共享
        is_plain_repo = repo_root.name in ("Cirno9TerrariaPlainMods", "tPlainModLoader") or (repo_root / "tPlainModLoader" / "tPlainModLoader.sln").is_file()
        if is_plain_repo:
            shared_target = repo_root.parent / "Cirno9TerrariaMods" / "GameSource"
            if shared_target.is_dir():
                ensure_junction(repo_root / "GameSource", shared_target)
            base_output_dir = repo_root / "GameSource"
        else:
            base_output_dir = repo_root / "GameSource"
            base_output_dir.mkdir(parents=True, exist_ok=True)
            # 若兄弟工作区存在，同步补齐其 Junction
            for cand_name in ("Cirno9TerrariaPlainMods", "tPlainModLoader"):
                cand_dir = repo_root.parent / cand_name
                if cand_dir.is_dir():
                    tpml_junction = cand_dir / "GameSource"
                    if not tpml_junction.exists():
                        ensure_junction(tpml_junction, base_output_dir)

    # 确定 Terraria / tModLoader 目录
    terraria_dir_str = args.terraria_dir or config.get("TerrariaDir") or r"C:\Games\Steam\steamapps\common\Terraria"
    tmodloader_dir_str = args.tmodloader_dir or config.get("TModLoaderDir") or r"C:\Games\Steam\steamapps\common\tModLoader"

    terraria_dir = Path(terraria_dir_str)
    tmodloader_dir = Path(tmodloader_dir_str)

    # 检查 ilspycmd
    if not check_ilspycmd():
        print("[Error] 未在系统 PATH 中找到 ilspycmd 工具！", file=sys.stderr)
        print("请通过以下命令全局安装 ilspycmd：", file=sys.stderr)
        print("  dotnet tool install -g ilspycmd", file=sys.stderr)
        sys.exit(1)

    targets_to_run = []
    if args.target in ("terraria", "all"):
        targets_to_run.append({
            "name": "原版 Terraria",
            "path": terraria_dir / "Terraria.exe",
            "out": base_output_dir / "Terraria"
        })
    if args.target in ("tmodloader", "all"):
        targets_to_run.append({
            "name": "tModLoader",
            "path": tmodloader_dir / "tModLoader.dll",
            "out": base_output_dir / "tModLoader"
        })

    success_count = 0
    for target in targets_to_run:
        if decompile_assembly(target["path"], target["out"], target["name"]):
            success_count += 1

    print("\n--------------------------------------------------")
    print(f"全部任务完成: 成功 {success_count}/{len(targets_to_run)} 个目标。")
    print(f"源码存放位置: {base_output_dir}")
    print("--------------------------------------------------")


if __name__ == "__main__":
    main()
