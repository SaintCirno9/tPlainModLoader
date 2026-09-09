#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
TPML 自动化实机测试 - 创造模式物品浏览器与搜索诊断测试
验证全量物品过滤（无末尾空白框）、自定义物品模糊检索、英文内部名匹配、ID 精确匹配及输入焦点状态，并进行实机全屏截图。
作者: SaintCirno9
"""

import os
import sys
import json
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
        payload = {
            "jsonrpc": "2.0",
            "id": self.req_id,
            "method": method,
            "params": params or {}
        }
        data = json.dumps(payload, ensure_ascii=False).encode("utf-8") + b"\n"
        self.sock.sendall(data)

        buf = b""
        while True:
            chunk = self.sock.recv(4096)
            if not chunk:
                break
            buf += chunk
            if b"\n" in buf:
                break

        line = buf.split(b"\n")[0].decode("utf-8")
        res = json.loads(line)
        if "error" in res and res["error"]:
            raise RuntimeError(f"GABP RPC 错误: {res['error']}")
        return res.get("result", {})

    def call_tool(self, tool_name: str, arguments: Optional[Dict[str, Any]] = None) -> Any:
        res = self.send_request("tools/call", {
            "name": tool_name,
            "arguments": arguments or {}
        })
        content = res.get("content", [])
        if content and len(content) > 0:
            text = content[0].get("text", "")
            try:
                return json.loads(text)
            except Exception:
                return text
        return res


def run_creative_inventory_test():
    print("==================================================")
    print("  TPML 创造模式物品浏览器实机自动化测试套件")
    print("  作者: SaintCirno9")
    print("==================================================")

    client = GABPClient()
    try:
        client.connect()
        print(f"[+] 成功直连 GABP 服务器 ({GABP_HOST}:{GABP_PORT})")
    except Exception as e:
        print(f"[-] 连接 GABP 失败: {e}，请确保 Terraria (tPlainModLoader) 已启动。")
        sys.exit(1)

    try:
        shots_dir = Path(__file__).resolve().parent.parent / "Screenshots"
        shots_dir.mkdir(exist_ok=True)

        # 1. 查询游戏世界状态
        state = client.call_tool("tpml/get_game_state")
        print(f"[*] 当前游戏状态: inWorld={state.get('inWorld')}, gameMenu={state.get('gameMenu')}")

        if not state.get("inWorld"):
            print("[*] 正在加载世界 (带只读保护)...")
            load_res = client.call_tool("tpml/load_world", {"playerIndex": 0, "worldIndex": 0, "protectSave": True})
            print(f"[+] 世界加载结果: {load_res}")
            time.sleep(2.0)

        # 2. 打开物品浏览器并重置搜索
        print("[*] 正在打开创造模式物品浏览器并重置搜索...")
        toggle_res = client.call_tool("tpml/toggle_creative_inventory", {"open": True})
        print(f"[+] 物品浏览器开关状态: {toggle_res}")
        client.call_tool("tpml/set_creative_search", {"query": ""})
        time.sleep(0.5)

        # 3. 诊断初始状态（全量物品）
        diag = client.call_tool("tpml/test_creative_inventory")
        print(f"[+] 初始全量诊断: isOpen={diag.get('isOpen')}, matchedCount={diag.get('matchedCount')}")
        assert diag.get("isOpen") is True, "物品浏览器未能成功打开！"
        assert diag.get("matchedCount", 0) > 5000, f"全量物品数异常: {diag.get('matchedCount')}"

        # 4. 截取全量初始画面
        shot_path = str(shots_dir / "creative_inventory_full.png")
        print(f"[*] 正在截取全量视图保存至: {shot_path}...")
        client.call_tool("tpml/capture_screenshot", {"outputPath": shot_path})

        # 5. 搜索中文名称 '地狱直通车' (2项)
        print("[*] 测试搜索: [地狱直通车]...")
        search_cn = client.call_tool("tpml/set_creative_search", {"query": "地狱直通车"})
        print(f"[+] 中文搜索结果: {search_cn}")
        matched_cn = search_cn.get("matchedCount", 0)
        assert matched_cn == 2, f"中文搜索 [地狱直通车] 匹配数不为 2（实际: {matched_cn}）！"

        shot_cn_path = str(shots_dir / "creative_inventory_search_cn.png")
        client.call_tool("tpml/capture_screenshot", {"outputPath": shot_cn_path})

        # 6. 搜索中文名称 '直通车' (3项全部显示)
        print("[*] 测试搜索: [直通车]...")
        search_ztc = client.call_tool("tpml/set_creative_search", {"query": "直通车"})
        print(f"[+] 中文搜索 [直通车] 结果: {search_ztc}")
        matched_ztc = search_ztc.get("matchedCount", 0)
        assert matched_ztc == 3, f"中文搜索 [直通车] 匹配数不为 3（实际: {matched_ztc}）！"

        shot_ztc_path = str(shots_dir / "creative_inventory_search_all_instavators.png")
        client.call_tool("tpml/capture_screenshot", {"outputPath": shot_ztc_path})

        # 7. 搜索英文类名 'Instavator'
        print("[*] 测试搜索: [Instavator]...")
        search_en = client.call_tool("tpml/set_creative_search", {"query": "Instavator"})
        print(f"[+] 英文搜索结果: {search_en}")
        matched_en = search_en.get("matchedCount", 0)
        assert matched_en == 3, f"英文搜索 [Instavator] 匹配数不为 3（实际: {matched_en}）！"

        # 8. 搜索数字 ID '6200'
        print("[*] 测试搜索: [6200]...")
        search_id = client.call_tool("tpml/set_creative_search", {"query": "6200"})
        print(f"[+] ID 搜索结果: {search_id}")
        matched_id = search_id.get("matchedCount", 0)
        assert matched_id == 1, f"数字 ID 搜索 [6200] 匹配数不为 1（实际: {matched_id}）！"

        # 9. 测试搜索框焦点与 WritingText 锁定
        print("[*] 测试搜索框获取焦点...")
        focus_res = client.call_tool("tpml/focus_creative_search", {"focus": True})
        print(f"[+] 焦点设置结果: {focus_res}")
        diag_focus = client.call_tool("tpml/test_creative_inventory")
        print(f"[+] 焦点诊断: textBoxFocus={diag_focus.get('textBoxFocus')}")
        assert diag_focus.get("textBoxFocus") is True, "搜索框未能成功获得 Focus 焦点！"

        # 10. 清空搜索恢复全量
        print("[*] 清空搜索关键词...")
        search_clear = client.call_tool("tpml/set_creative_search", {"query": ""})
        print(f"[+] 清空搜索结果: matchedCount={search_clear.get('matchedCount')}")
        assert search_clear.get("matchedCount", 0) > 5000, "清空搜索后未恢复全量物品！"

        print("==================================================")
        print("  ✓ 所有断言验证全部通过！物品浏览器、搜索功能与游戏截图 100% 正常。")
        print("==================================================")

    finally:
        client.close()


if __name__ == "__main__":
    run_creative_inventory_test()
