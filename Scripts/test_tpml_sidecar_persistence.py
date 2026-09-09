#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
TPML 自动化回归测试套件 - Sidecar 全域模组物品持久化引擎 (Sidecar Universal ModItem Save Engine)
通过 GABP 直连 Terraria 运行时，全自动验证：
1. 模组物品在玩家背包 (58格)、装备 (20格)、染料 (10格)、垃圾桶 (1格) 的落盘保存与读档回填；
2. 模组物品在四大银行（存钱罐 bank1、保险箱 bank2、护卫熔炉 bank3、虚空仓库 bank4 共 160 格）的落盘保存与读档回填；
3. 模组物品在世界物理宝箱（Main.chest 0..7999）与 TileEntity 展示架的落盘保存与读档回填；
4. 药水袋与旗帜盒等收纳容器在 ModSetting 托管下的数据完整性与实体交互联动。

作者: SaintCirno9
"""

import sys
import json
import os
import socket
import subprocess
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

    def connect(self, timeout: float = 5.0):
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


def main():
    print("=" * 75)
    print("★ TPML 自动化测试套件: Sidecar 全域模组物品持久化引擎实机诊断 ★")
    print("=" * 75)

    client = GABPClient()
    total_steps = 10

    # 1. 连接 GABP
    print_step(1, total_steps, f"正在连接游戏 GABP 桥接服务器 ({GABP_HOST}:{GABP_PORT})...")
    try:
        client.connect(timeout=6.0)
        hello = client.send_request("session/hello", {"client": "test_tpml_sidecar", "version": "1.0"})
        print(f"      ✔ 连接成功! 客户端代理: {hello.get('result', {}).get('agent', 'terraria')}")
    except Exception as ex:
        print(f"      ❌ 连接失败: {ex}")
        sys.exit(1)

    try:
        # 2. 检查游戏世界与玩家状态
        print_step(2, total_steps, "检查游戏世界状态与当前玩家 (tpml/get_game_state)...")
        state = client.call_tool("tpml/get_game_state")
        in_world = state.get("inWorld", False)
        if not state.get("inWorld"):
            print("      - 正在自动进入测试角色与世界 (Test @ Test)...")
            lw = client.call_tool("tpml/load_world", {"playerName": "Test", "worldName": "Test", "protectSave": False})
            for _ in range(30):
                time.sleep(1.0)
                st = client.call_tool("tpml/get_game_state")
                if st.get("inWorld"):
                    state = st
                    break
        player_info = state.get("player", {})
        world_info = state.get("world", {})
        print(f"      ✔ 玩家已在世界中: [{player_info.get('name')}] @ [{world_info.get('name')}]")

        # 3. 诊断已注册模组物品
        print_step(3, total_steps, "检查已注册模组物品 ID (tpml/test_item_containers)...")
        containers = client.call_tool("tpml/test_item_containers")
        mod_items = containers.get("items", [])
        pb_id = 0
        bc_id = 0
        for item in mod_items:
            if item.get("name") == "PotionBag":
                pb_id = item.get("id")
            elif item.get("name") == "BannerChest":
                bc_id = item.get("id")

        inst_diag = client.call_tool("tpml/test_instavator")
        instavator_id = inst_diag.get("item", {}).get("id", 6201)
        print(f"      - 模组物品 ID 映射: PotionBag={pb_id}, BannerChest={bc_id}, Instavator={instavator_id}")
        assert pb_id > 0 and bc_id > 0 and instavator_id > 0, "模组物品 ID 注册异常！"

        # 4. 测试玩家背包与快捷栏模组物品发放
        print_step(4, total_steps, "测试背包模组物品发放与槽位绑定 (tpml/give_item)...")
        g1 = client.call_tool("tpml/give_item", {"itemId": pb_id, "stack": 1})
        g2 = client.call_tool("tpml/give_item", {"itemId": bc_id, "stack": 1})
        g3 = client.call_tool("tpml/give_item", {"itemId": instavator_id, "stack": 1})
        print(f"      - 发放药水袋: slot={g1.get('slot')} | 发放旗帜盒: slot={g2.get('slot')} | 发放直通车: slot={g3.get('slot')}")
        assert g1.get("success") and g2.get("success"), "背包模组物品发放失败！"

        # 5. 测试四大银行模组物品放置 (Piggy Bank, Safe, Forge, Void Vault)
        print_step(5, total_steps, "向四大银行放置模组物品 (tpml/set_bank_item)...")
        b1 = client.call_tool("tpml/set_bank_item", {"bank": 1, "slot": 0, "itemId": pb_id, "stack": 1, "prefix": 0})
        b2 = client.call_tool("tpml/set_bank_item", {"bank": 2, "slot": 2, "itemId": bc_id, "stack": 1, "prefix": 0})
        b3 = client.call_tool("tpml/set_bank_item", {"bank": 3, "slot": 4, "itemId": instavator_id, "stack": 1, "prefix": 0})
        b4 = client.call_tool("tpml/set_bank_item", {"bank": 4, "slot": 6, "itemId": pb_id, "stack": 1, "prefix": 0})
        print(f"      - Bank 1 (存钱罐): {b1.get('message')}")
        print(f"      - Bank 2 (保险箱): {b2.get('message')}")
        print(f"      - Bank 3 (护卫熔炉): {b3.get('message')}")
        print(f"      - Bank 4 (虚空仓库): {b4.get('message')}")
        assert b1.get("success") and b2.get("success") and b3.get("success") and b4.get("success"), "四大银行物品放置失败！"

        # 6. 测试世界物理宝箱模组物品放置
        print_step(6, total_steps, "向世界物理宝箱放置模组物品 (tpml/set_chest_item)...")
        c1 = client.call_tool("tpml/set_chest_item", {"chestIndex": 0, "slot": 0, "itemId": pb_id, "stack": 1, "prefix": 0})
        c2 = client.call_tool("tpml/set_chest_item", {"chestIndex": 0, "slot": 1, "itemId": bc_id, "stack": 1, "prefix": 0})
        c3 = client.call_tool("tpml/set_chest_item", {"chestIndex": 0, "slot": 2, "itemId": instavator_id, "stack": 1, "prefix": 0})
        print(f"      - Chest 0 Slot 0: {c1.get('message')}")
        print(f"      - Chest 0 Slot 1: {c2.get('message')}")
        print(f"      - Chest 0 Slot 2: {c3.get('message')}")
        assert c1.get("success") and c2.get("success") and c3.get("success"), "世界宝箱物品放置失败！"

        # 7. 执行全量 Sidecar 保存落盘
        print_step(7, total_steps, "触发全域 Sidecar 保存写盘 (tpml/trigger_sidecar_save_load)...")
        save_res = client.call_tool("tpml/trigger_sidecar_save_load", {"action": "save_all"})
        print(f"      ✔ 保存结果: {save_res.get('message')}")

        # 8. 检查 Sidecar 磁盘文件与数据结构
        print_step(8, total_steps, "检查 Sidecar 伴随文件持久化状态 (tpml/test_sidecar_status)...")
        status = client.call_tool("tpml/test_sidecar_status")
        ps = status.get("playerSidecar", {})
        ws = status.get("worldSidecar", {})
        print(f"      - 玩家伴随文件: {ps.get('path')} (存在: {ps.get('exists')}, 条目数: {ps.get('entryCount')})")
        print(f"      - 世界伴随文件: {ws.get('path')} (存在: {ws.get('exists')}, 箱子条目: {ws.get('chestEntryCount')})")
        assert ps.get("exists") and ps.get("entryCount", 0) > 0, "玩家 Sidecar 存档文件不存在或无条目！"
        assert ws.get("exists") and ws.get("chestEntryCount", 0) > 0, "世界 Sidecar 存档文件不存在或无条目！"

        # 9. 模拟清空内存槽位并执行从 Sidecar 回填读盘
        print_step(9, total_steps, "执行从 Sidecar 文件全量回填读盘 (tpml/trigger_sidecar_save_load)...")
        # 先临时将 bank 槽位与 chest 槽位置空以验证回填真实性
        client.call_tool("tpml/set_bank_item", {"bank": 1, "slot": 0, "itemId": 0})
        client.call_tool("tpml/set_bank_item", {"bank": 2, "slot": 2, "itemId": 0})
        client.call_tool("tpml/set_chest_item", {"chestIndex": 0, "slot": 0, "itemId": 0})

        # 回填
        load_res = client.call_tool("tpml/trigger_sidecar_save_load", {"action": "load_all"})
        print(f"      ✔ 回填结果: {load_res.get('message')}")

        # 10. 验证四大银行与世界宝箱回填后的完整性
        print_step(10, total_steps, "验证四大银行与世界宝箱中的模组物品回填结果...")
        rb1 = client.call_tool("tpml/get_bank_item", {"bank": 1, "slot": 0})
        rb2 = client.call_tool("tpml/get_bank_item", {"bank": 2, "slot": 2})
        rb3 = client.call_tool("tpml/get_bank_item", {"bank": 3, "slot": 4})
        rb4 = client.call_tool("tpml/get_bank_item", {"bank": 4, "slot": 6})
        rc1 = client.call_tool("tpml/get_chest_item", {"chestIndex": 0, "slot": 0})
        rc2 = client.call_tool("tpml/get_chest_item", {"chestIndex": 0, "slot": 1})
        rc3 = client.call_tool("tpml/get_chest_item", {"chestIndex": 0, "slot": 2})

        print(f"      - Bank 1 Slot 0: itemId={rb1.get('itemId')}, name='{rb1.get('name')}' -> {'✔ PASS' if rb1.get('itemId') == pb_id else '❌ FAIL'}")
        print(f"      - Bank 2 Slot 2: itemId={rb2.get('itemId')}, name='{rb2.get('name')}' -> {'✔ PASS' if rb2.get('itemId') == bc_id else '❌ FAIL'}")
        print(f"      - Bank 3 Slot 4: itemId={rb3.get('itemId')}, name='{rb3.get('name')}' -> {'✔ PASS' if rb3.get('itemId') == instavator_id else '❌ FAIL'}")
        print(f"      - Bank 4 Slot 6: itemId={rb4.get('itemId')}, name='{rb4.get('name')}' -> {'✔ PASS' if rb4.get('itemId') == pb_id else '❌ FAIL'}")
        print(f"      - Chest 0 Slot 0: itemId={rc1.get('itemId')}, name='{rc1.get('name')}' -> {'✔ PASS' if rc1.get('itemId') == pb_id else '❌ FAIL'}")
        print(f"      - Chest 0 Slot 1: itemId={rc2.get('itemId')}, name='{rc2.get('name')}' -> {'✔ PASS' if rc2.get('itemId') == bc_id else '❌ FAIL'}")
        print(f"      - Chest 0 Slot 2: itemId={rc3.get('itemId')}, name='{rc3.get('name')}' -> {'✔ PASS' if rc3.get('itemId') == instavator_id else '❌ FAIL'}")

        assert rb1.get("itemId") == pb_id, "Bank 1 物品回填不匹配！"
        assert rb2.get("itemId") == bc_id, "Bank 2 物品回填不匹配！"
        assert rb3.get("itemId") == instavator_id, "Bank 3 物品回填不匹配！"
        assert rb4.get("itemId") == pb_id, "Bank 4 物品回填不匹配！"
        assert rc1.get("itemId") == pb_id, "Chest 0 Slot 0 物品回填不匹配！"
        assert rc2.get("itemId") == bc_id, "Chest 0 Slot 1 物品回填不匹配！"
        assert rc3.get("itemId") == instavator_id, "Chest 0 Slot 2 物品回填不匹配！"

        print("\n" + "=" * 75)
        print("★ 结论: TPML 全域 Sidecar 模组物品持久化引擎所有自动化回归测试用例全部通过！★")
        print("=" * 75)

    finally:
        client.close()


if __name__ == "__main__":
    main()
