# -*- coding: utf-8 -*-
"""
tModLoader .tmod 解包、审查与反编译工具
Author: SaintCirno9
"""
import argparse
import hashlib
import io
import os
import shutil
import struct
import subprocess
import sys
import zlib
from pathlib import Path


def find_repo_root() -> Path:
    """获取仓库根目录"""
    return Path(__file__).resolve().parent.parent


def ensure_junction(junction_path: Path, target_path: Path) -> bool:
    """确保目录联接存在且有效；若为悬空坏联接则自动清理重建"""
    if not target_path.is_dir():
        return False
    if junction_path.is_dir() and junction_path.exists():
        return True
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

def rawimg_to_png(data: bytes) -> bytes | None:
    """将 tModLoader 的 .rawimg (RGBA32) 转换为标准 PNG 字节流"""
    if len(data) < 12:
        return None
    version, width, height = struct.unpack("<iii", data[:12])
    if version != 1 or width <= 0 or height <= 0:
        return None
    raw_pixels = data[12:]
    if len(raw_pixels) < width * height * 4:
        return None

    row_size = 1 + width * 4
    scanlines = bytearray(height * row_size)
    for y in range(height):
        scanlines[y * row_size] = 0  # Filter: None
        scanlines[y * row_size + 1 : (y + 1) * row_size] = raw_pixels[y * width * 4 : (y + 1) * width * 4]

    compressed = zlib.compress(bytes(scanlines))

    def make_chunk(chunk_type: bytes, chunk_data: bytes) -> bytes:
        length = struct.pack(">I", len(chunk_data))
        crc = struct.pack(">I", zlib.crc32(chunk_type + chunk_data) & 0xFFFFFFFF)
        return length + chunk_type + chunk_data + crc

    signature = b"\x89PNG\r\n\x1a\n"
    ihdr = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)
    return signature + make_chunk(b"IHDR", ihdr) + make_chunk(b"IDAT", compressed) + make_chunk(b"IEND", b"")


def read_string(f):
    length = 0
    shift = 0
    while True:
        b = f.read(1)[0]
        length |= (b & 0x7F) << shift
        if (b & 0x80) == 0:
            break
        shift += 7
    return f.read(length).decode("utf-8")


def check_ilspycmd() -> bool:
    """检查 ilspycmd 是否可用"""
    return shutil.which("ilspycmd") is not None


def inspect_tmod_header(tmod_path: str):
    """读取 .tmod 文件头部元数据"""
    with open(tmod_path, "rb") as f:
        magic = f.read(4)
        if magic != b"TMOD":
            raise ValueError(f"Invalid magic: {magic}, expected b'TMOD'")

        tml_ver = read_string(f)
        hash_bytes = f.read(20)
        sig_bytes = f.read(256)
        data_len = struct.unpack("<i", f.read(4))[0]

        payload = f.read(data_len)
        computed_hash = hashlib.sha1(payload).digest()
        if hash_bytes != computed_hash:
            print(f"[Warning] SHA1 mismatch! Header: {hash_bytes.hex()}, Computed: {computed_hash.hex()}")
        else:
            print(f"[Unpacker] SHA1 verification passed: {hash_bytes.hex()}")

        buf = io.BytesIO(payload)
        mod_name = read_string(buf)
        mod_ver = read_string(buf)
        file_count = struct.unpack("<i", buf.read(4))[0]

        files = []
        for _ in range(file_count):
            name = read_string(buf)
            size = struct.unpack("<i", buf.read(4))[0]
            csize = struct.unpack("<i", buf.read(4))[0]
            files.append((name, size, csize))

        return {
            "tml_ver": tml_ver,
            "mod_name": mod_name,
            "mod_ver": mod_ver,
            "file_count": file_count,
            "files": files,
            "buf": buf,
        }


def unpack_tmod(tmod_path: str, output_dir: Path, clean: bool = False) -> tuple[str, str, Path]:
    """解包 .tmod 文件至指定目录"""
    print(f"[Unpacker] Reading {tmod_path}...")
    meta = inspect_tmod_header(tmod_path)
    mod_name = meta["mod_name"]
    mod_ver = meta["mod_ver"]
    tml_ver = meta["tml_ver"]
    file_count = meta["file_count"]
    files = meta["files"]
    buf = meta["buf"]

    print(f"[Unpacker] Mod: {mod_name} v{mod_ver} (TML {tml_ver}), File count: {file_count}")

    if clean and output_dir.exists():
        print(f"[Unpacker] Cleaning existing output dir: {output_dir}")
        shutil.rmtree(output_dir)

    output_dir.mkdir(parents=True, exist_ok=True)
    for name, size, csize in files:
        cdata = buf.read(csize)
        if size != csize:
            data = zlib.decompress(cdata, -zlib.MAX_WBITS)
        else:
            data = cdata

        target_path = output_dir / name.replace("/", os.sep)
        target_path.parent.mkdir(parents=True, exist_ok=True)
        with open(target_path, "wb") as out_f:
            out_f.write(data)
        if name.endswith(".rawimg"):
            png_bytes = rawimg_to_png(data)
            if png_bytes:
                png_path = target_path.with_suffix(".png")
                with open(png_path, "wb") as png_f:
                    png_f.write(png_bytes)
                print(f"  Extracted & Converted PNG: {name} -> {png_path.name} ({len(png_bytes)} bytes)")
            else:
                print(f"  Extracted: {name} ({size} bytes)")
        else:
            print(f"  Extracted: {name} ({size} bytes)")

    print(f"[Unpacker] All {file_count} files successfully extracted to {output_dir}")
    return mod_name, mod_ver, output_dir


def decompile_mod_dll(dll_path: Path, output_source_dir: Path) -> bool:
    """使用 ilspycmd 反编译 Mod DLL"""
    if not dll_path.is_file():
        print(f"[Error] 未找到待反编译的 DLL: {dll_path}", file=sys.stderr)
        return False

    if not check_ilspycmd():
        print("[Warn] 系统未安装 ilspycmd，跳过反编译。如需反编译请运行: dotnet tool install -g ilspycmd", file=sys.stderr)
        return False

    output_source_dir.mkdir(parents=True, exist_ok=True)
    print("==================================================")
    print(f"正在反编译模组程序集: {dll_path.name}")
    print(f"  源文件: {dll_path}")
    print(f"  源码输出目录: {output_source_dir}")
    print("==================================================")

    cmd = [
        "ilspycmd",
        "-p",
        "-o", str(output_source_dir),
        str(dll_path)
    ]

    try:
        proc = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8")
        if proc.returncode != 0:
            print(f"[Error] 反编译失败 (退出码 {proc.returncode}):\n{proc.stderr}", file=sys.stderr)
            return False

        cs_files = list(output_source_dir.rglob("*.cs"))
        print(f"[Success] 反编译完成！共生成 {len(cs_files)} 个 C# 源文件。")
        return True
    except Exception as e:
        print(f"[Error] 执行 ilspycmd 异常: {e}", file=sys.stderr)
        return False


def main():
    parser = argparse.ArgumentParser(description="tModLoader .tmod 解包与反编译工具")
    parser.add_argument("tmod", help="目标 .tmod 文件路径")
    parser.add_argument("-o", "--output", help="自定义解包输出目录 (默认为 TModSource/<ModName>/v<Version>/Extracted)")
    parser.add_argument("-d", "--decompile", action="store_true", help="解包后自动反编译主程序集 DLL 到 Source/ 目录")
    parser.add_argument("--clean", action="store_true", help="若输出目录已存在则在解包前清空")
    args = parser.parse_args()

    tmod_path = Path(args.tmod).resolve()
    if not tmod_path.exists():
        print(f"Error: File not found: {tmod_path}", file=sys.stderr)
        sys.exit(1)

    repo_root = find_repo_root()

    # 预读元数据以确定规范路径
    with open(tmod_path, "rb") as f:
        meta = inspect_tmod_header(str(tmod_path))
        mod_name = meta["mod_name"]
        mod_ver = meta["mod_ver"]

    if args.output:
        extracted_dir = Path(args.output).resolve()
        source_dir = extracted_dir.parent / "Source"
    else:
        # 遵循 TModSource 规范路径 (支持跨工作区 Junction 共享)
        is_plain_repo = repo_root.name in ("Cirno9TerrariaPlainMods", "tPlainModLoader") or (repo_root / "tPlainModLoader" / "tPlainModLoader.sln").is_file()
        if is_plain_repo:
            shared_target = repo_root.parent / "Cirno9TerrariaMods" / "TModSource"
            if shared_target.is_dir():
                ensure_junction(repo_root / "TModSource", shared_target)
        else:
            for cand_name in ("Cirno9TerrariaPlainMods", "tPlainModLoader"):
                cand_dir = repo_root.parent / cand_name
                if cand_dir.is_dir():
                    tpml_junction = cand_dir / "TModSource"
                    if not tpml_junction.exists():
                        ensure_junction(tpml_junction, repo_root / "TModSource")
        version_dir = repo_root / "TModSource" / mod_name / f"v{mod_ver}"
        extracted_dir = version_dir / "Extracted"
        source_dir = version_dir / "Source"

    # 执行解包
    unpack_tmod(str(tmod_path), extracted_dir, clean=args.clean)

    # 若指定反编译
    if args.decompile:
        # 寻找对应的 <mod_name>.dll
        dll_name = f"{mod_name}.dll"
        target_dll = extracted_dir / dll_name
        if not target_dll.exists():
            # 尝试搜索其它 dll
            candidate_dlls = list(extracted_dir.glob("*.dll"))
            if candidate_dlls:
                target_dll = candidate_dlls[0]

        if target_dll.exists():
            decompile_mod_dll(target_dll, source_dir)
        else:
            print(f"[Info] 解包结果中未找到可供反编译的 DLL 文件 ({dll_name})。")

    print("\n--------------------------------------------------")
    print(f"模组: {mod_name} (v{mod_ver})")
    print(f"解包产物: {extracted_dir}")
    if args.decompile:
        print(f"反编译源码: {source_dir}")
    print("--------------------------------------------------")


if __name__ == "__main__":
    main()

