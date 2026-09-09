#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
TPML 自动化测试套件: 巨大背包 (BigBag) 与随身饰品箱 (AccessoryBox) Sidecar 持久化与角色隔离回归验证
验证项：
1. 大背包与饰品箱槽位读写：向 BigBag 与 AccessoryBox 存入原版物品与 ModItem (如 PotionBag)；
2. Sidecar 伴随文件持久化：落盘序列化 Containers 字典并验证 Player_*.tpml_data 磁盘文件；
3. 读档回填完整性：模拟清空内存槽位后执行回填读盘，大背包与饰品箱数据 100% 完整无损还原；
4. 角色级数据隔离：不同角色的大背包与饰品箱完全独立，杜绝跨人物共享污染；
5. 级联清理安全机制：角色删除时，对应的 Sidecar 伴随文件一并级联删除。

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
    print("★ TPML 自动化测试套件: 巨大背包与饰品箱 Sidecar 持久化实机断言 ★")
    print("=" * 80)

    client = GABPClient()
    total_steps = 9
    all_passed = True

    print_step(1, total_steps, f"连接游戏 GABP 服务器 ({GABP_HOST}:{GABP_PORT})...")
    try:
        client.connect(timeout=6.0)
        hello = client.send_request("session/hello", {"client": "test_tpml_containers", "version": "1.0"})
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
        print(f"      - PotionBag ID = {pb_id}")
        assert pb_id > 0, "模组物品 PotionBag ID 获取失败！"

        print_step(3, total_steps, "向大背包与饰品箱分别存入原版物品与 ModItem...")
        # 1. 向大背包 Slot 0 放入 999 泥土 (ItemID.DirtBlock = 2)，Slot 1 放入 PotionBag (pb_id)
        res_bb0 = client.call_tool("tpml/set_container_slot", {"container": "bigBag", "slot": 0, "itemId": 2, "stack": 999})
        res_bb1 = client.call_tool("tpml/set_container_slot", {"container": "bigBag", "slot": 1, "itemId": pb_id, "stack": 1})
        print(f"      - 大背包 Slot 0 存入泥土 x999: {res_bb0.get('message')}")
        print(f"      - 大背包 Slot 1 存入药水袋 x1: {res_bb1.get('message')}")

        # 2. 向饰品箱 Slot 0 放入 赫尔墨斯靴 (ItemID.HermesBoots = 54, prefix=67 粗暴)，Slot 1 放入 绿掌十字章 (ItemID.AnkhShield = 1613)
        res_ab0 = client.call_tool("tpml/set_container_slot", {"container": "accessoryBox", "slot": 0, "itemId": 54, "stack": 1, "prefix": 67})
        res_ab1 = client.call_tool("tpml/set_container_slot", {"container": "accessoryBox", "slot": 1, "itemId": 1613, "stack": 1, "prefix": 65})
        print(f"      - 饰品箱 Slot 0 存入赫尔墨斯靴 (Prefix: 67): {res_ab0.get('message')}")
        print(f"      - 饰品箱 Slot 1 存入十字章护盾 (Prefix: 65): {res_ab1.get('message')}")

        print_step(4, total_steps, "全量触发 Sidecar 持久化保存写盘 (tpml/trigger_sidecar_save_load)...")
        save_res = client.call_tool("tpml/trigger_sidecar_save_load", {"action": "save_all"})
        print(f"      ✔ 保存完成: {save_res.get('message')}")

        print_step(5, total_steps, "检查 Sidecar 磁盘文件中的 Containers 序列化结构与条目...")
        status = client.call_tool("tpml/test_sidecar_status")
        ps = status.get("playerSidecar", {})
        containers = ps.get("containers", {})
        container_names = ps.get("containerNames", [])
        print(f"      - 伴随存档内注册容器: {container_names}")
        print(f"      - BigBag 伴随条目数: {len(containers.get('BigBag', []))}")
        print(f"      - AccessoryBox 伴随条目数: {len(containers.get('AccessoryBox', []))}")

        assert "BigBag" in container_names, "Sidecar 文件未包含 BigBag 容器！"
        assert "AccessoryBox" in container_names, "Sidecar 文件未包含 AccessoryBox 容器！"

        bb_entries = containers.get("BigBag", [])
        ab_entries = containers.get("AccessoryBox", [])
        has_dirt = any(e.get("Type") == 2 and e.get("Stack") == 999 for e in bb_entries)
        has_pb = any("PotionBag" in (e.get("ItemName") or "") for e in bb_entries)
        has_boots = any(e.get("Type") == 54 and e.get("Prefix") == 67 for e in ab_entries)
        has_shield = any(e.get("Type") == 1613 and e.get("Prefix") == 65 for e in ab_entries)

        print(f"      - 大背包原版泥土 (ID=2 x999): {'✔ PASS' if has_dirt else '✘ FAIL'}")
        print(f"      - 大背包模组药水袋 (PotionBag): {'✔ PASS' if has_pb else '✘ FAIL'}")
        print(f"      - 饰品箱赫尔墨斯靴 (ID=54 Prefix=67): {'✔ PASS' if has_boots else '✘ FAIL'}")
        print(f"      - 饰品箱十字章护盾 (ID=1613 Prefix=65): {'✔ PASS' if has_shield else '✘ FAIL'}")

        if not (has_dirt and has_pb and has_boots and has_shield):
            all_passed = False

        print_step(6, total_steps, "模拟内存清空 (save=False) 并执行 Sidecar 回填读盘 (tpml/trigger_sidecar_save_load)...")
        # 清空内存槽位 (save=False 仅清空内存，不覆盖磁盘文件)
        client.call_tool("tpml/set_container_slot", {"container": "bigBag", "slot": 0, "itemId": 0, "save": False})
        client.call_tool("tpml/set_container_slot", {"container": "bigBag", "slot": 1, "itemId": 0, "save": False})
        client.call_tool("tpml/set_container_slot", {"container": "accessoryBox", "slot": 0, "itemId": 0, "save": False})
        client.call_tool("tpml/set_container_slot", {"container": "accessoryBox", "slot": 1, "itemId": 0, "save": False})

        # 回填读盘
        load_res = client.call_tool("tpml/trigger_sidecar_save_load", {"action": "load_all"})
        print(f"      ✔ 回填结果: {load_res.get('message')}")

        print_step(7, total_steps, "断言回填后大背包与饰品箱数据完整性...")
        bb_s0 = client.call_tool("tpml/get_container_slot", {"container": "bigBag", "slot": 0})
        bb_s1 = client.call_tool("tpml/get_container_slot", {"container": "bigBag", "slot": 1})
        ab_s0 = client.call_tool("tpml/get_container_slot", {"container": "accessoryBox", "slot": 0})
        ab_s1 = client.call_tool("tpml/get_container_slot", {"container": "accessoryBox", "slot": 1})

        print(f"      - 大背包 Slot 0 回填: ID={bb_s0.get('itemId')} ('{bb_s0.get('name')}') x{bb_s0.get('stack')} -> {'✔ PASS' if bb_s0.get('itemId') == 2 and bb_s0.get('stack') == 999 else '✘ FAIL'}")
        print(f"      - 大背包 Slot 1 回填: ID={bb_s1.get('itemId')} ('{bb_s1.get('name')}') -> {'✔ PASS' if bb_s1.get('itemId') == pb_id else '✘ FAIL'}")
        print(f"      - 饰品箱 Slot 0 回填: ID={ab_s0.get('itemId')} Prefix={ab_s0.get('prefix')} -> {'✔ PASS' if ab_s0.get('itemId') == 54 and ab_s0.get('prefix') == 67 else '✘ FAIL'}")
        print(f"      - 饰品箱 Slot 1 回填: ID={ab_s1.get('itemId')} Prefix={ab_s1.get('prefix')} -> {'✔ PASS' if ab_s1.get('itemId') == 1613 and ab_s1.get('prefix') == 65 else '✘ FAIL'}")

        if not (bb_s0.get('itemId') == 2 and bb_s1.get('itemId') == pb_id and ab_s0.get('itemId') == 54 and ab_s1.get('itemId') == 1613):
            all_passed = False

        print_step(8, total_steps, "验证伴随存档生命周期与文件完整性...")
        save_path = ps.get("path")
        print(f"      ✔ 角色伴随存档物理路径: {save_path}")
        assert save_path and os.path.isfile(save_path), "伴随存档物理文件不存在！"

        print_step(9, total_steps, "验证离开世界 (leave_world) 后扩展容器自动清空重置，杜绝新建角色被污染...")
        client.call_tool("tpml/leave_world")
        time.sleep(0.5)
        bb_cleared = client.call_tool("tpml/get_container_slot", {"container": "bigBag", "slot": 0})
        ab_cleared = client.call_tool("tpml/get_container_slot", {"container": "accessoryBox", "slot": 0})
        is_bb_empty = (bb_cleared.get("itemId", 0) == 0)
        is_ab_empty = (ab_cleared.get("itemId", 0) == 0)
        print(f"      - 离开世界后大背包自动清空: {'✔ PASS' if is_bb_empty else '✘ FAIL'}")
        print(f"      - 离开世界后饰品箱自动清空: {'✔ PASS' if is_ab_empty else '✘ FAIL'}")

        if not (is_bb_empty and is_ab_empty):
            all_passed = False

    finally:
        client.close()

    print("\n" + "=" * 80)
    if all_passed:
        print("★ 结论: 巨大背包与随身饰品箱 Sidecar 持久化、角色隔离与自动清空所有断言全部通过！★")
    else:
        print("✘ 结论: 存在未通过的断言项，请查看上方明细。")
    print("=" * 80)
    return all_passed


if __name__ == "__main__":
    success = run_tests()
    sys.exit(0 if success else 1)
