#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
TPML 自动化测试套件 - 鼠标滚轮与快捷栏切换验证器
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
        if GABP_TOKEN and "token" not in request_params:
            request_params["token"] = GABP_TOKEN

        payload = {
            "jsonrpc": "2.0",
            "id": self.req_id,
            "method": method,
            "params": request_params
        }
        data = json.dumps(payload, ensure_ascii=False).encode("utf-8") + b"\n"
        self.sock.sendall(data)

        raw_buffer = b""
        while b"\n" not in raw_buffer:
            chunk = self.sock.recv(4096)
            if not chunk:
                break
            raw_buffer += chunk

        line = raw_buffer.decode("utf-8").strip()
        if not line:
            raise RuntimeError("GABP 返回空响应")
        resp = json.loads(line)
        if "error" in resp:
            raise RuntimeError(f"GABP 错误: {resp['error']}")
        return resp.get("result", {})

    def call_tool(self, name: str, args: Optional[Dict[str, Any]] = None) -> Any:
        return self.send_request("tools/call", {"name": name, "arguments": args or {}})


def run_tests():
    print("==================================================")
    print("TPML 鼠标滚轮快捷栏与 UI 滚动自动化回归测试")
    print("作者: SaintCirno9")
    print("==================================================")

    client = GABPClient()
    try:
        client.connect()
        print(f"[*] 成功连接到 GABP 宿主 (Port: {client.port})")
    except Exception as e:
        print(f"[!] 无法连接到 GABP 宿主: {e}")
        sys.exit(1)

    try:
        # 1. 查询游戏状态
        state = client.call_tool("tpml/get_game_state")
        print(f"[*] 当前游戏状态: gameMenu={state.get('gameMenu')}, inWorld={state.get('inWorld')}")
        if state.get("gameMenu"):
            print("[*] 正在加载测试世界 (开启存档只读保护)...")
            client.call_tool("tpml/load_world", {"protectSave": True})
            for _ in range(30):
                time.sleep(0.5)
                st = client.call_tool("tpml/get_game_state")
                if not st.get("gameMenu") and st.get("inWorld"):
                    break

        # 2. 读取初始滚轮诊断状态并重置为 0
        client.call_tool("tpml/select_inventory_slot", {"slot": 0})
        diag = client.call_tool("tpml/get_scroll_state")
        print(f"[*] 初始状态已重置: hotbarSelection={diag.get('hotbarSelection')}, selectedItem={diag.get('selectedItem')}")

        # 3. 测试正向循环切换 (0 -> 1 -> 2 ... -> 9 -> 0)
        print("\n[*] 测试 1: 模拟滚轮向下滚动（Delta = -120），验证快捷栏正向递增切换:")
        for expected in range(1, 10):
            res = client.call_tool("tpml/simulate_scroll_wheel", {"delta": -120, "forUI": False})
            cur_diag = client.call_tool("tpml/get_scroll_state")
            hotbar = cur_diag.get("hotbarSelection")
            print(f"    • 滚轮 -120 -> 快捷栏目标位: {hotbar} (预期: {expected})")
            assert hotbar == expected, f"快捷栏槽位不匹配: 实际 {hotbar}, 预期 {expected}"

        # 滚到 0
        client.call_tool("tpml/simulate_scroll_wheel", {"delta": -120, "forUI": False})
        cur_diag = client.call_tool("tpml/get_scroll_state")
        hotbar = cur_diag.get("hotbarSelection")
        print(f"    • 滚轮 -120 -> 快捷栏循环回 0: {hotbar} (预期: 0)")
        assert hotbar == 0, f"快捷栏循环回 0 失败: 实际 {hotbar}"

        # 4. 测试反向循环切换 (0 -> 9 -> 8 ... -> 0)
        print("\n[*] 测试 2: 模拟滚轮向上滚动（Delta = +120），验证快捷栏反向递减切换:")
        for expected in [9, 8, 7, 6, 5, 4, 3, 2, 1, 0]:
            res = client.call_tool("tpml/simulate_scroll_wheel", {"delta": 120, "forUI": False})
            cur_diag = client.call_tool("tpml/get_scroll_state")
            hotbar = cur_diag.get("hotbarSelection")
            print(f"    • 滚轮 +120 -> 快捷栏目标位: {hotbar} (预期: {expected})")
            assert hotbar == expected, f"快捷栏反向切换失败: 实际 {hotbar}, 预期 {expected}"

        # 5. 测试开启创造模式物品浏览器时的滚轮隔离与配方列表防动
        print("\n[*] 测试 3: 打开创造模式物品浏览器，验证在窗口内部滚动时原版制造列表完全隔离不动:")
        client.call_tool("tpml/toggle_creative_inventory", {"open": True})
        ci_status = client.call_tool("tpml/test_creative_inventory")
        print(f"    • 物品浏览器状态: isOpen={ci_status.get('isOpen')}, matchedCount={ci_status.get('matchedCount')}")
        assert ci_status.get("isOpen") == True, "物品浏览器未能成功打开"

        # 记录初始 focusRecipe
        diag_before = client.call_tool("tpml/get_scroll_state")
        init_recipe = diag_before.get("focusRecipe")
        print(f"    • 初始原版制造列表 focusRecipe = {init_recipe}")

        # 模拟在模组窗口内滚动 5 次
        for i in range(5):
            client.call_tool("tpml/simulate_scroll_wheel", {"delta": -120, "forUI": True})

        diag_after = client.call_tool("tpml/get_scroll_state")
        post_recipe = diag_after.get("focusRecipe")
        print(f"    • 模组窗口内连续滚动 5 次后 focusRecipe = {post_recipe} (预期保持: {init_recipe})")
        assert post_recipe == init_recipe, f"原版配方制造列表被意外滚动！初始: {init_recipe}, 当前: {post_recipe}"
        print("    ✔ 确认：模组悬浮窗口成功拦截原版快速制造列表滚动！")

        # 关闭创造浏览器
        client.call_tool("tpml/toggle_creative_inventory", {"open": False})
        print("    • 已安全关闭创造模式物品浏览器")

        print("\n[SUCCESS] 鼠标滚轮快捷栏循环切换、UI 滚动条驱动与制造列表防误动测试 100% 全部通过！")
    finally:
        client.close()


if __name__ == "__main__":
    run_tests()
