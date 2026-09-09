#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
将 tModLoader 解包出的 .rawimg 格式还原转换为标准 PNG 图片。
作者: SaintCirno9
"""

import struct
import zlib
from pathlib import Path

def write_png(width: int, height: int, rgba_data: bytes, output_path: Path):
    """纯 Python 生成未压缩/标准压缩的 PNG 文件"""
    # PNG 签名
    png_signature = b'\x89PNG\r\n\x1a\n'

    # IHDR Chunk
    # 宽(4), 高(4), 位深(1)=8, 颜色类型(1)=6 (RGBA), 压缩(1)=0, 滤波(1)=0, 隔行(1)=0
    ihdr_data = struct.pack('>IIBBBBB', width, height, 8, 6, 0, 0, 0)
    ihdr_crc = zlib.crc32(b'IHDR' + ihdr_data)
    ihdr_chunk = struct.pack('>I', len(ihdr_data)) + b'IHDR' + ihdr_data + struct.pack('>I', ihdr_crc)

    # IDAT Chunk (图像数据每行前缀 0 表示无滤波)
    raw_scanlines = bytearray()
    row_bytes = width * 4
    for y in range(height):
        raw_scanlines.append(0) # filter type 0 (None)
        start = y * row_bytes
        raw_scanlines.extend(rgba_data[start:start + row_bytes])

    compressed_idat = zlib.compress(bytes(raw_scanlines), level=9)
    idat_crc = zlib.crc32(b'IDAT' + compressed_idat)
    idat_chunk = struct.pack('>I', len(compressed_idat)) + b'IDAT' + compressed_idat + struct.pack('>I', idat_crc)

    # IEND Chunk
    iend_crc = zlib.crc32(b'IEND')
    iend_chunk = struct.pack('>I', 0) + b'IEND' + struct.pack('>I', iend_crc)

    with open(output_path, 'wb') as f:
        f.write(png_signature)
        f.write(ihdr_chunk)
        f.write(idat_chunk)
        f.write(iend_chunk)

def convert_rawimg(rawimg_path: Path, png_path: Path):
    with open(rawimg_path, 'rb') as f:
        data = f.read()

    if len(data) < 12:
        return False

    version, width, height = struct.unpack('<iii', data[:12])
    expected = 12 + width * height * 4
    if len(data) < expected:
        return False

    rgba_data = data[12:expected]
    png_path.parent.mkdir(parents=True, exist_ok=True)
    write_png(width, height, rgba_data, png_path)
    print(f"✔ 转换成功: {rawimg_path.name} -> {png_path} ({width}x{height})")
    return True

if __name__ == '__main__':
    import argparse
    import sys

    parser = argparse.ArgumentParser(description="将 tModLoader 解包出的 .rawimg 格式还原转换为标准 PNG 图片")
    parser.add_argument("rawimg", nargs="?", help="单文件输入 .rawimg 路径")
    parser.add_argument("png", nargs="?", help="单文件输出 .png 路径")
    parser.add_argument("--src-dir", help="批量输入目录")
    parser.add_argument("--dest-dir", help="批量输出目录")
    args = parser.parse_args()

    if args.rawimg and args.png:
        success = convert_rawimg(Path(args.rawimg), Path(args.png))
        sys.exit(0 if success else 1)

    repo_root = Path(__file__).resolve().parent.parent

    # 定位 TModSource 目录（支持单仓与跨仓联接）
    src_candidates = [
        repo_root / "TModSource" / "Fargowiltas" / "v3.3.6.7" / "Extracted",
        repo_root.parent / "Cirno9TerrariaMods" / "TModSource" / "Fargowiltas" / "v3.3.6.7" / "Extracted",
    ]
    src_base = Path(args.src_dir) if args.src_dir else next((c for c in src_candidates if c.is_dir()), src_candidates[0])

    # 定位 FargoItems Resources 目录（支持单仓与嵌套仓）
    dest_candidates = [
        repo_root / "Mods" / "FargoItems" / "FargoItems" / "Resources",
        repo_root.parent / "Cirno9TerrariaPlainMods" / "Mods" / "FargoItems" / "FargoItems" / "Resources",
        repo_root / "tPlainModLoader" / "Mods" / "FargoItems" / "FargoItems" / "Resources",
        repo_root.parent / "tPlainModLoader" / "Mods" / "FargoItems" / "FargoItems" / "Resources",
    ]
    dest_base = Path(args.dest_dir) if args.dest_dir else next((c for c in dest_candidates if c.parent.is_dir()), dest_candidates[0])

    if not src_base.is_dir():
        print(f"[Warn] 未找到原始提取资源目录: {src_base}")
        sys.exit(0)

    # 1. 转换 Instavator
    convert_rawimg(src_base / "Items/Explosives/Instavator.rawimg", dest_base / "Instavator.png")
    # 2. 转换 HalfInstavator
    convert_rawimg(src_base / "Items/Explosives/HalfInstavator.rawimg", dest_base / "HalfInstavator.png")
    # 3. 转换 DoubleObsidianInstavator
    convert_rawimg(src_base / "Items/Explosives/DoubleObsidianInstabridge.rawimg", dest_base / "DoubleObsidianInstavator.png")
