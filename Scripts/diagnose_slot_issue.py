#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
单步背包切换与状态高频探针诊断脚本
用于精准定位切换快捷栏槽位时道具减少/消失的触发条件
作者: SaintCirno9
"""
import json
import os
import socket
import sys
import time
from pathlib import Path

GABP_HOST = "127.0.0.1"
GABP_PORT = 49153
GABP_TOKEN = None

_GABS_BRIDGE_FILE = Path.home() / ".gabs" / "terraria" / "bridge.json"
if _GABS_BRIDGE_FILE.is_file():
    try:
        _bridge = json.loads(_GABS_BRIDGE_FILE.read_text(encoding="utf-8"))
        GABP_PORT = int(_bridge.get("port", GABP_PORT))
        GABP_TOKEN = _bridge.get("token")
    except Exception:
        pass

class GABPClient:
    def __init__(self, host=GABP_HOST, port=GABP_PORT):
        self.host = host
        self.port = port
        self.sock = None
        self.req_id = 1

    def connect(self):
        self.sock = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
        self.sock.settimeout(5.0)
        self.sock.connect((self.host, self.port))

    def close(self):
        if self.sock:
            self.sock.close()
            self.sock = None

    def call_tool(self, tool_name, arguments=None):
        self.req_id += 1
        msg = {
            "version": "gabp/1",
            "id": str(self.req_id),
            "type": "request",
            "method": "tools/call",
            "params": {
                "name": tool_name,
                "arguments": arguments or {}
            }
        }
        self.sock.sendall((json.dumps(msg) + "\n").encode("utf-8"))
        
        resp_str = ""
        buf = bytearray()
        while True:
            c = self.sock.recv(1)
            if not c:
                break
            buf.extend(c)
            if buf.endswith(b"\n"):
                line = buf.decode("utf-8", errors="ignore").strip()
                if line.startswith("{"):
                    resp_str = line
                    break
                buf.clear()
        
        if not resp_str:
            raise RuntimeError("空响应")
        resp = json.loads(resp_str)
        if "error" in resp and resp["error"]:
            raise RuntimeError(resp["error"])
        return resp.get("result", {})

def main():
    print(f"[*] 正在连接 GABP 服务器 ({GABP_HOST}:{GABP_PORT})...")
    client = GABPClient()
    client.connect()
    try:
        state = client.call_tool("tpml/get_game_state")
        if not state.get("inWorld"):
            print("正在进入世界...")
            client.call_tool("tpml/load_world")
            for _ in range(15):
                time.sleep(1.0)
                if client.call_tool("tpml/get_game_state").get("inWorld"):
                    break

        print("[*] 正在发放 3 款直通车各 5 个...")
        client.call_tool("tpml/give_item", {"itemId": 6200, "stack": 5})
        client.call_tool("tpml/give_item", {"itemId": 6201, "stack": 5})
        client.call_tool("tpml/give_item", {"itemId": 6202, "stack": 5})

        for target_id, hotbar_slot in [(6200, 0), (6201, 1), (6202, 2)]:
            inv = client.call_tool("tpml/get_inventory")
            matched = next((it for it in inv.get("items", []) if it.get("id") == target_id), None)
            if matched and matched.get("slot") != hotbar_slot:
                client.call_tool("tpml/swap_inventory_slots", {"fromSlot": matched.get("slot"), "toSlot": hotbar_slot})

        def print_status(tag):
            inv = client.call_tool("tpml/get_inventory")
            st = client.call_tool("tpml/get_game_state")
            p = st.get("player", {})
            items = inv.get("items", [])
            s0 = next((f"{it.get('name')} x{it.get('stack')}" for it in items if it.get("slot") == 0), "(空)")
            s1 = next((f"{it.get('name')} x{it.get('stack')}" for it in items if it.get("slot") == 1), "(空)")
            s2 = next((f"{it.get('name')} x{it.get('stack')}" for it in items if it.get("slot") == 2), "(空)")
            print(f"[{tag}] sel={p.get('selectedItem')} held={p.get('heldItemId')} anim={p.get('itemAnimation')} | Slot0: {s0} | Slot1: {s1} | Slot2: {s2}")

        print_status("初始化完成")

        print("\n---> 执行 select_inventory_slot(0)...")
        res0 = client.call_tool("tpml/select_inventory_slot", {"slot": 0})
        print(f"  返回: {res0.get('message')}")
        for i in range(5):
            time.sleep(0.1)
            print_status(f"slot0 后 +{(i+1)*100}ms")

        print("\n---> 执行 select_inventory_slot(1)...")
        res1 = client.call_tool("tpml/select_inventory_slot", {"slot": 1})
        print(f"  返回: {res1.get('message')}")
        for i in range(5):
            time.sleep(0.1)
            print_status(f"slot1 后 +{(i+1)*100}ms")

        print("\n---> 执行 select_inventory_slot(2)...")
        res2 = client.call_tool("tpml/select_inventory_slot", {"slot": 2})
        print(f"  返回: {res2.get('message')}")
        for i in range(5):
            time.sleep(0.1)
            print_status(f"slot2 后 +{(i+1)*100}ms")

    finally:
        client.close()

if __name__ == "__main__":
    main()
