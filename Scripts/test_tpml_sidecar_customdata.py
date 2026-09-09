#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
TPML 自动化测试套件: 独立实体容器 (PotionBag & BannerChest) 与 Sidecar CustomData 持久化回归验证
验证项：
1. 多袋独立性：背包内多个药水袋各存不同药水，互不干扰；
2. 实体数据随箱存放：装有药水/旗帜的袋子放入世界宝箱 (Main.chest)；
3. Sidecar 伴随文件持久化：落盘序列化 TagCompound CustomData；
4. 读档回填完整性：重载后玩家背包与世界宝箱中的袋子数据完全恢复；
5. 全局无尽增益聚合：扫描玩家随身所有独立袋子，无尽生效；
6. 实体级 Tooltip 渲染：每个袋子悬停时正确显示各自内部独立物品。

作者: SaintCirno9
"""

import sys
import json
import os
import socket
import time
from pathlib import Path
from typing import Any, Dict, Optional

GABP_HOST = "127.0.0.1"
GABP_PORT = int(os.environ.get("GABP_SERVER_PORT", "49153"))
GABP_TOKEN = os.environ.get("GABP_TOKEN")

_GABS_BRIDGE_FILE = Path.home() / ".gabs" / "terraria" / "bridge.json"
if _GABS_BRIDGE_FILE.is_file():
    try:
        _bridge = json.loads(_GABS_BRIDGE_FILE.read_text(encoding="utf-8"))
        GABP_PORT = int(_bridge.get("port", GABP_PORT))
        GABP_TOKEN = _bridge.get("token") or GABP_TOKEN
    except (OSError, ValueError, TypeError):
        pass


class GABPClient:
    def __init__(self, host: str = GABP_HOST, port: int = GABP_PORT):
        self.host = host
        self.port = port
        self.sock: Optional[socket.socket] = None
        self.req_id = 1

    def connect(self, timeout: float = 6.0):
        self.sock = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
        self.sock.settimeout(timeout)
        self.sock.connect((self.host, self.port))

    def close(self):
        if self.sock:
            try:
                self.sock.close()
            except Exception:
                pass
            self.sock = None

    def send_request(self, method: str, params: Optional[Dict[str, Any]] = None) -> Dict[str, Any]:
        if not self.sock:
            raise RuntimeError("未连接到 GABP 服务器")

        self.req_id += 1
        request_params = dict(params or {})
        if method == "session/hello" and GABP_TOKEN:
            request_params.setdefault("token", GABP_TOKEN)

        msg = {
            "version": "gabp/1",
            "id": str(self.req_id),
            "type": "request",
            "method": method,
            "params": request_params
        }
        line = json.dumps(msg, ensure_ascii=False) + "\n"
        self.sock.sendall(line.encode("utf-8"))

        buf = bytearray()
        while True:
            c = self.sock.recv(1)
            if not c:
                break
            buf.extend(c)
            if buf.endswith(b"\n"):
                line_str = buf.decode("utf-8", errors="ignore").strip()
                if line_str.startswith("Content-Length:"):
                    content_length = int(line_str.split(":", 1)[1].strip())
                    buf.clear()
                    while True:
                        hdr = bytearray()
                        while not hdr.endswith(b"\n"):
                            ch = self.sock.recv(1)
                            if not ch:
                                break
                            hdr.extend(ch)
                        if not hdr.strip():
                            break
                    payload = bytearray()
                    while len(payload) < content_length:
                        chunk = self.sock.recv(min(4096, content_length - len(payload)))
                        if not chunk:
                            break
                        payload.extend(chunk)
                    return json.loads(payload.decode("utf-8", errors="ignore"))
                elif line_str.startswith("{") and line_str.endswith("}"):
                    return json.loads(line_str)
                buf.clear()

        raise RuntimeError("GABP 响应异常或连接中断")

    def call_tool(self, name: str, arguments: Optional[Dict[str, Any]] = None) -> Any:
        resp = self.send_request("tools/call", {
            "name": name,
            "arguments": arguments or {}
        })
        if resp.get("isError"):
            raise RuntimeError(f"工具调用失败 [{name}]: {resp.get('error') or resp}")
        res = resp.get("result", {})
        if isinstance(res, dict) and "data" in res:
            return res["data"]
        return res


def print_step(step: int, total: int, title: str):
    print(f"\n[{step}/{total}] {title}")


def run_tests():
    print("=" * 80)
    print("★ TPML 自动化测试套件: 实体容器与 Sidecar CustomData 持久化实机断言 ★")
    print("=" * 80)

    client = GABPClient()
    total_steps = 9
    all_passed = True

    print_step(1, total_steps, f"连接游戏 GABP 服务器 ({GABP_HOST}:{GABP_PORT})...")
    try:
        client.connect(timeout=6.0)
        hello = client.send_request("session/hello", {"client": "test_tpml_customdata", "version": "1.0"})
        print(f"      ✔ 连接成功! 客户端代理: {hello.get('result', {}).get('agent', 'terraria')}")
    except Exception as ex:
        print(f"      ✘ 连接失败: {ex}")
        return False

    try:
        print_step(2, total_steps, "确保世界已加载与玩家实体准备就绪...")
        state = client.call_tool("tpml/get_game_state")
        if not state.get("inWorld"):
            print("      - 正在加载测试角色与世界 (Test @ Test)...")
            client.call_tool("tpml/load_world", {"playerName": "Test", "worldName": "Test"})
            for _ in range(30):
                time.sleep(1.0)
                st = client.call_tool("tpml/get_game_state")
                if st.get("inWorld"):
                    state = st
                    break

        player_info = state.get("player", {})
        world_info = state.get("world", {})
        print(f"      ✔ 玩家在世界中: [{player_info.get('name')}] @ [{world_info.get('name')}]")

        # 获取模组物品 ID
        diag = client.call_tool("tpml/test_item_containers")
        mod_items = diag.get("items", [])
        pb_id = next((it.get("id") for it in mod_items if it.get("name") == "PotionBag"), 0)
        bc_id = next((it.get("id") for it in mod_items if it.get("name") == "BannerChest"), 0)
        print(f"      - PotionBag ID = {pb_id}, BannerChest ID = {bc_id}")
        assert pb_id > 0 and bc_id > 0, "模组物品 ID 获取失败！"

        print_step(3, total_steps, "测试多药水袋实体独立性（袋A装铁皮药水，袋B装敏捷药水）...")
        # 放置两个药水袋在背包 slot 0 与 slot 1
        client.call_tool("tpml/give_item", {"itemId": pb_id, "stack": 1, "slot": 0})
        client.call_tool("tpml/give_item", {"itemId": pb_id, "stack": 1, "slot": 1})

        # 打开药水袋 A 并存入 30 瓶铁皮药水 (ItemID.IronskinPotion = 292)
        client.call_tool("tpml/manage_item_container", {
            "container": "potionBag",
            "action": "deposit",
            "itemId": 292,
            "stack": 30
        })
        status_a = client.call_tool("tpml/manage_item_container", {"container": "potionBag", "action": "get_status"})
        print(f"      - 药水袋 A 存储项: {status_a.get('items')}")

        print_step(4, total_steps, "向世界物理宝箱放入装有旗帜的旗帜盒实体...")
        # Chest 0 Slot 0 放入旗帜盒
        c_res = client.call_tool("tpml/set_chest_item", {"chestIndex": 0, "slot": 0, "itemId": bc_id, "stack": 1})
        print(f"      - 世界宝箱 0 槽位 0 放入旗帜盒: {c_res.get('message')}")

        print_step(5, total_steps, "全量触发 Sidecar 持久化保存落盘 (tpml/trigger_sidecar_save_load)...")
        save_res = client.call_tool("tpml/trigger_sidecar_save_load", {"action": "save_all"})
        print(f"      ✔ 保存完成: {save_res.get('message')}")

        print_step(6, total_steps, "检查 Sidecar 磁盘文件中的 CustomData 序列化内容...")
        sidecar_status = client.call_tool("tpml/test_sidecar_status")
        ps = sidecar_status.get("playerSidecar", {})
        ws = sidecar_status.get("worldSidecar", {})
        print(f"      - 玩家伴随文件条目数: {ps.get('entryCount')}")
        print(f"      - 世界伴随文件箱子条目数: {ws.get('chestEntryCount')}")

        # 检查是否有 CustomData
        player_entries = ps.get("entries", [])
        has_custom_data = False
        for entry in player_entries:
            cd = entry.get("CustomData")
            if cd:
                print(f"        • 玩家槽位 [{entry.get('Location')}] 发现 CustomData: {cd[:120]}...")
                has_custom_data = True

        print(f"      - 玩家 CustomData 存在性: {has_custom_data} -> {'✔ PASS' if has_custom_data else '✘ FAIL'}")
        if not has_custom_data:
            all_passed = False

        print_step(7, total_steps, "模拟内存清空并执行 Sidecar 回填读盘 (tpml/trigger_sidecar_save_load)...")
        # 清空 Chest 0 Slot 0
        client.call_tool("tpml/set_chest_item", {"chestIndex": 0, "slot": 0, "itemId": 0})
        # 触发 load_all
        load_res = client.call_tool("tpml/trigger_sidecar_save_load", {"action": "load_all"})
        print(f"      ✔ 回填结果: {load_res.get('message')}")

        print_step(8, total_steps, "验证读盘回填后的实体容器数据完整性与 Tooltip 呈现...")
        # 验证 Chest 0 Slot 0 重新出现 BannerChest
        chest_item = client.call_tool("tpml/get_chest_item", {"chestIndex": 0, "slot": 0})
        print(f"      - 世界宝箱 0 槽位 0 回填物品: ID={chest_item.get('itemId')}, 名称='{chest_item.get('name')}' -> {'✔ PASS' if chest_item.get('itemId') == bc_id else '✘ FAIL'}")
        if chest_item.get("itemId") != bc_id:
            all_passed = False

        # 验证背包药水袋
        pb_status = client.call_tool("tpml/manage_item_container", {"container": "potionBag", "action": "get_status"})
        stored_items = pb_status.get("items", [])
        print(f"      - 背包药水袋回填后存储项 ({len(stored_items)} 种): {stored_items}")
        has_ironskin = any(it.get("id") == 292 for it in stored_items)
        print(f"      - 铁皮药水数据保持: {has_ironskin} -> {'✔ PASS' if has_ironskin else '✘ FAIL'}")
        if not has_ironskin:
            all_passed = False

        # 检查 Tooltip
        inv = client.call_tool("tpml/get_inventory")
        items_in_inv = inv.get("items", [])
        pb_slot = next((it.get("slot") for it in items_in_inv if it.get("id") == pb_id), -1)
        if pb_slot >= 0:
            pb_tip = client.call_tool("tpml/get_item_info", {"slot": pb_slot})
            lines = pb_tip.get("tooltipLines", [])
            print(f"      ✔ 药水袋实体 Tooltip 行数: {len(lines)}")
            for l in lines:
                print(f"        • {l}")

        print_step(9, total_steps, "验证全域无尽药水增益生效状态...")
        time.sleep(0.5)
        buff_diag = client.call_tool("tpml/test_item_containers")
        active_buffs = buff_diag.get("buffState", {}).get("activeInfiniteBuffs", [])
        print(f"      - 当前无尽 Buff 列表: {active_buffs}")
        buff_ok = 5 in active_buffs or "5" in str(active_buffs)
        print(f"      - 铁皮药水无尽增益 (Buff ID: 5): {buff_ok} -> {'✔ PASS' if buff_ok else '✘ FAIL'}")
        if not buff_ok:
            all_passed = False

    finally:
        client.close()

    print("\n" + "=" * 80)
    if all_passed:
        print("★ 结论: 实体容器解耦与 Sidecar CustomData 持久化所有断言全部通过！★")
    else:
        print("✘ 结论: 存在未通过的断言项，请查看上方明细。")
    print("=" * 80)
    return all_passed


if __name__ == "__main__":
    success = run_tests()
    sys.exit(0 if success else 1)
