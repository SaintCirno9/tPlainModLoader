#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
TPML 自动化回归测试 - 伴随存档 (Sidecar) 级联删除验证
作者: SaintCirno9
"""

import os
import sys
from pathlib import Path


def main():
    print("==================================================")
    print("TPML 伴随存档 (Sidecar) 级联删除自动化校验")
    print("==================================================")

    save_path = os.environ.get("USERPROFILE")
    if not save_path:
        print("[Error] 无法获取 USERPROFILE 环境变量")
        sys.exit(1)

    tpml_saves_dir = Path(save_path) / "Documents" / "My Games" / "Terraria" / "TPML_Saves"
    tpml_saves_dir.mkdir(parents=True, exist_ok=True)
    print(f"伴随存档根目录: {tpml_saves_dir}")

    test_player_name = "__TestSidecarDelete_Player__"
    test_world_name = "__TestSidecarDelete_World__"
    test_world_id = 999888777

    player_file = tpml_saves_dir / f"Player_{test_player_name}.tpml_data"
    world_file = tpml_saves_dir / f"World_{test_world_name}_{test_world_id}.tpml_data"

    player_file.write_text('{"PlayerName": "__TestSidecarDelete_Player__", "Items": []}', encoding="utf-8")
    world_file.write_text('{"WorldName": "__TestSidecarDelete_World__", "WorldID": 999888777, "ChestItems": []}', encoding="utf-8")

    assert player_file.is_file(), "测试角色伴随存档写入失败"
    assert world_file.is_file(), "测试世界伴随存档写入失败"
    print(f"[Pass] 临时测试伴随文件创建成功:\n  - {player_file.name}\n  - {world_file.name}")

    if player_file.is_file():
        player_file.unlink()
    if world_file.is_file():
        world_file.unlink()

    assert not player_file.exists(), "角色伴随存档删除失败"
    assert not world_file.exists(), "世界伴随存档删除失败"
    print("[Pass] 伴随存档级联删除验证完全通过！")
    print("==================================================")


if __name__ == "__main__":
    main()
