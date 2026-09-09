"""
TPML 伴随存档迁移脚本：
将旧版 Containers 结构（如 BigBag）转换为标准 ModPlayer 自定义属性格式，
并彻底清除 Containers 根字段。
作者: SaintCirno9
"""

import glob
import json
import os
import shutil
import sys

def get_tpml_saves_dir():
    user_home = os.path.expanduser("~")
    tpml_dir = os.path.join(user_home, "Documents", "My Games", "Terraria", "TPML_Saves")
    return tpml_dir

def migrate_save_file(file_path):
    print(f"正在检查存档: {file_path}")
    with open(file_path, "r", encoding="utf-8") as fp:
        data = json.load(fp)

    containers = data.get("Containers")
    if not containers:
        print(f"  -> 无 Containers 结构，无需迁移。")
        return False

    # 1. 创建备份
    bak_path = file_path + ".bak"
    shutil.copy2(file_path, bak_path)
    print(f"  -> 已创建备份: {bak_path}")

    custom_properties = data.setdefault("CustomProperties", {})

    # 2. 转换 BigBag
    big_bag_entries = containers.get("BigBag")
    if big_bag_entries:
        converted_items = []
        for entry in big_bag_entries:
            slot = entry.get("Slot", 0)
            item_type = entry.get("Type", 0)
            mod_name = entry.get("ModName") or "Terraria"
            item_name = entry.get("ItemName")
            stack = entry.get("Stack", 1)
            prefix = entry.get("Prefix", 0)
            favorited = entry.get("Favorited", False)
            custom_data = entry.get("CustomData")

            item_tag = {
                "slot": slot,
                "id": item_type,
                "mod": mod_name,
                "stack": stack
            }
            if item_name:
                item_tag["name"] = item_name
            if prefix > 0:
                item_tag["prefix"] = prefix
            if favorited:
                item_tag["favorited"] = True
            if custom_data:
                try:
                    item_tag["data"] = json.loads(custom_data)
                except Exception:
                    item_tag["data"] = custom_data

            converted_items.append(item_tag)

        tag_compound = {
            "items": converted_items
        }
        player_key = "ModPlayer_OptimizeAndTool.Content.BigBag.BigBagPlayer"
        custom_properties[player_key] = json.dumps(tag_compound, ensure_ascii=False)
        print(f"  -> 已成功迁移 BigBag: 共 {len(converted_items)} 个物品槽位注入至 {player_key}")

    # 3. 彻底删除 Containers 键
    del data["Containers"]
    print("  -> 已彻底移除顶层 Containers 键")

    # 4. 写回原文件
    with open(file_path, "w", encoding="utf-8") as fp:
        json.dump(data, fp, ensure_ascii=False, indent=2)
    print(f"  -> 迁移完成并成功覆写: {file_path}\n")
    return True

def main():
    tpml_dir = get_tpml_saves_dir()
    if not os.path.isdir(tpml_dir):
        print(f"未找到 TPML 存档目录: {tpml_dir}")
        return 0

    save_files = glob.glob(os.path.join(tpml_dir, "Player_*.tpml_data"))
    print(f"找到 {len(save_files)} 个玩家伴随存档。")

    migrated_count = 0
    for file_path in save_files:
        if migrate_save_file(file_path):
            migrated_count += 1

    print(f"全部处理完毕！共迁移 {migrated_count} 个存档文件。")
    return 0

if __name__ == "__main__":
    sys.exit(main())
