#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
TPML 自动化诊断测试套件 - 背包融合 (Inventory Fusion) 与生命木魔杖材料识别验证器
通过 GABP (Game Agent Bridge Protocol) 直连 Terraria 运行时，
全自动进入 Test 世界，验证框架级 InventoryFusionManager 数据源注册、
大背包 (BigBag) 物品融合、生命木魔杖 (LivingWoodWand) 挥动与放置可用性判定、
魔杖/外部源精确材料扣除以及油漆涂料识别等核心全链路功能。

作者: SaintCirno9
"""

import json
import os
import socket
import sys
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
                elif line_str:
                    try:
                        return json.loads(line_str)
                    except json.JSONDecodeError:
                        continue
        raise RuntimeError("GABP 响应流异常终止")

    def call_tool(self, tool_name: str, arguments: Optional[Dict[str, Any]] = None) -> Any:
        resp = self.send_request("tools/call", {"name": tool_name, "arguments": arguments or {}})
        if "error" in resp:
            raise RuntimeError(f"工具调用失败 [{tool_name}]: {resp['error']}")
        return resp.get("result", {})


def run_inventory_fusion_tests():
    print("=================================================================")
    print("  TPML 自动化测试: 背包融合 (Inventory Fusion) 与生命木魔杖材料断言")
    print("=================================================================")

    client = GABPClient()
    try:
        client.connect()
    except Exception as ex:
        print(f"[-] 无法连接到 GABP 端口 {GABP_PORT}: {ex}")
        print("    请确保 Terraria 游戏已通过 GABS 启动并加载 TPMLBridge。")
        return 1

    try:
        # 1. 握手
        hello_resp = client.send_request("session/hello", {"client": "test_tpml_inventory_fusion.py"})
        print(f"[+] GABP 握手成功: server={hello_resp.get('server', {}).get('name', 'unknown')}")

        # 2. 检查世界状态
        state = client.call_tool("tpml/get_game_state")
        print(f"[*] 当前游戏状态: inWorld={state.get('inWorld')}, gameMenu={state.get('gameMenu')}")

        if not state.get("inWorld"):
            print("[*] 正在加载测试世界 (playerName='Test', worldName='Test')...")
            load_resp = client.call_tool("tpml/load_world", {
                "playerName": "Test",
                "worldName": "Test",
                "protectSave": True
            })
            print(f"[+] 世界加载结果: {load_resp.get('message', load_resp)}")

            # 等待进入世界
            for _ in range(30):
                time.sleep(1.0)
                st = client.call_tool("tpml/get_game_state")
                if st.get("inWorld"):
                    print(f"[+] 成功进入世界: player='{st.get('playerName')}', world='{st.get('worldName')}'")
                    break
            else:
                print("[-] 等待进入世界超时！")
                return 1

        # 3. 运行全量背包融合断言
        print("\n[*] 正在执行背包融合核心链路全量断言 (tpml/test_inventory_fusion)...")
        fusion_result = client.call_tool("tpml/test_inventory_fusion")
        print("[*] 诊断报告原始响应:")
        print(json.dumps(fusion_result, indent=2, ensure_ascii=False))

        success = fusion_result.get("success", False)
        active_sources = fusion_result.get("sourceIds", [])
        has_item_wood = fusion_result.get("hasItemWood", False)
        count_wood = fusion_result.get("countItemWood", 0)
        can_use_wand = fusion_result.get("canUseWand", False)
        can_place_wand = fusion_result.get("canPlaceWandTile", False)
        consume_result = fusion_result.get("consumeResult", False)
        count_after = fusion_result.get("countAfterConsume", 0)
        bigbag_after = fusion_result.get("bigBagSlot0StackAfter", 0)
        found_paint = fusion_result.get("foundPaintSuccess", False)
        blueprint_plan = fusion_result.get("blueprintPlanPossible", False)
        blueprint_exec = fusion_result.get("blueprintExecuteSuccess", False)
        portable_loom = fusion_result.get("portableLivingLoomSuccess", False)

        print("\n------------------- 诊断指标核验 -------------------")
        print(f"  1. 激活外部数据源列表: {active_sources} -> {'[PASS]' if 'OptimizeAndTool.BigBag' in active_sources else '[FAIL]'}")
        print(f"  2. 大背包木材 HasItem(9) 识别: {has_item_wood} -> {'[PASS]' if has_item_wood else '[FAIL]'}")
        print(f"  3. 大背包木材 CountItem(9) 统计: {count_wood} (预期 50) -> {'[PASS]' if count_wood == 50 else '[FAIL]'}")
        print(f"  4. 生命木魔棒 (ID 832) 挥动判定: {can_use_wand} -> {'[PASS]' if can_use_wand else '[FAIL]'}")
        print(f"  5. 生命木魔棒物块放置可用性: {can_place_wand} -> {'[PASS]' if can_place_wand else '[FAIL]'}")
        print(f"  6. 框架聚合材料自动消耗: {consume_result} -> {'[PASS]' if consume_result else '[FAIL]'}")
        print(f"  7. 消耗后剩余总数: {count_after} (预期 49) -> {'[PASS]' if count_after == 49 else '[FAIL]'}")
        print(f"  8. 大背包第0格剩余堆叠: {bigbag_after} (预期 49) -> {'[PASS]' if bigbag_after == 49 else '[FAIL]'}")
        print(f"  9. 大背包油漆 (ID 1073) 检索识别: {found_paint} -> {'[PASS]' if found_paint else '[FAIL]'}")
        print(f" 10. 蓝图魔杖大背包原材料自动制造计算 (BuildPlan): {blueprint_plan} -> {'[PASS]' if blueprint_plan else '[FAIL]'}")
        print(f" 11. 蓝图魔杖大背包原材料自动扣减 (ExecutePlan): {blueprint_exec} -> {'[PASS]' if blueprint_exec else '[FAIL]'}")
        print(f" 12. 大背包随身工作站与生命木织机环境识别 (LivingLoom->Loom/Bench): {portable_loom} -> {'[PASS]' if portable_loom else '[FAIL]'}")
        print("-----------------------------------------------------")

        if success:
            print("\n[SUCCESS] 恭喜！背包融合系统、生命木魔杖、蓝图制造与随身工作站全链路实机自动化测试 100% 通过！")
            return 0
        else:
            print(f"\n[FAILURE] 实机测试未完全通过: {fusion_result.get('message')}")
            return 1

    finally:
        # 安全退出世界
        try:
            print("\n[*] 正在安全退出世界以复位状态...")
            client.call_tool("tpml/leave_world")
        except Exception:
            pass
        client.close()


if __name__ == "__main__":
    sys.exit(run_inventory_fusion_tests())
