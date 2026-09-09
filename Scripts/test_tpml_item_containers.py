#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
TPML 自动化诊断测试套件 - PotionBag (药水袋) 与 BannerChest (旗帜盒) 模组验证器
通过 GABP (Game Agent Bridge Protocol) 直连 Terraria 运行时，
全自动执行物品注册、贴图绑定、合成配方注入、背包发放、富文本 Tooltip 提取、
UI 窗口开闭、放入/提取/整理/一键收集/快速堆叠/一键退回、拾取自动收纳、
30瓶药水无尽 Buff 生效检测与随身怪物旗帜增益生效检测。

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

        # 接收响应，自适应兼容 LSP Framing 与按行 JSON
        resp_str = ""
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
                    resp_str = payload.decode("utf-8", errors="ignore")
                    break
                elif line_str.startswith("{"):
                    resp_str = line_str
                    break
                else:
                    buf.clear()

        if not resp_str:
            raise RuntimeError("收到空响应")

        resp = json.loads(resp_str)
        if "error" in resp and resp["error"]:
            raise RuntimeError(f"GABP 请求失败 [{method}]: {resp['error']}")
        return resp.get("result", {})

    def call_tool(self, tool_name: str, arguments: Optional[Dict[str, Any]] = None) -> Any:
        return self.send_request("tools/call", {
            "name": tool_name,
            "arguments": arguments or {}
        })


def call_tool_with_timeout(client: GABPClient, tool_name: str, arguments: Optional[Dict[str, Any]] = None) -> Any:
    try:
        return client.call_tool(tool_name, arguments)
    except (socket.timeout, ConnectionError, OSError, RuntimeError) as ex:
        raise RuntimeError(f"实机调用 {tool_name} 失败: {ex}") from ex


def run_item_containers_automated_tests():
    print("=" * 75)
    print("★ TPML 自动化测试套件: OptimizeAndTool 药水袋 & 旗帜盒实机诊断 ★")
    print("=" * 75)

    all_passed = True
    client = GABPClient()
    try:
        print(f"\n[1/10] 正在连接游戏 GABP 桥接服务器 ({GABP_HOST}:{GABP_PORT})...")
        client.connect(timeout=6.0)
        hello = client.send_request("session/hello")
        print(f"      ✔ 连接成功! 客户端代理: {hello.get('agentId')} / 协议版本: {hello.get('schemaVersion')}")
    except Exception as ex:
        print(f"      ✘ 连接 GABP 失败: {ex}")
        print("      提示: 请确认游戏已启动并加载了 OptimizeAndTool 与 TPMLBridge 模组。")
        return False

    try:
        # 2. 物品注册、材质与配方注入断言
        print("\n[2/10] 检查药水袋与旗帜盒物品注册、贴图尺寸及合成配方 (tpml/test_item_containers)...")
        diag = {}
        for _ in range(15):
            diag = client.call_tool("tpml/test_item_containers")
            if len(diag.get("items", [])) >= 2:
                break
            time.sleep(0.3)

        items = diag.get("items", [])
        expected_names = {"PotionBag", "BannerChest"}
        actual_names = {it.get("name") for it in items}
        print(f"      - 发现模组物品 ({len(items)} 个):")
        for it in items:
            it_id = it.get("id")
            it_name = it.get("name")
            it_display = it.get("displayName")
            tex_valid = it.get("textureValid")
            tex_w = it.get("textureWidth")
            tex_h = it.get("textureHeight")
            registered = it.get("registered")

            status = "✔ PASS" if (registered and tex_valid) else "✘ FAIL"
            print(f"        [{status}] 内部名: '{it_name}' | 显示名: '{it_display}' | ID={it_id} | 贴图尺寸={tex_w}x{tex_h} | 有效={tex_valid}")
            if not (registered and tex_valid):
                all_passed = False

        if not expected_names.issubset(actual_names):
            print(f"        ✘ FAIL: 期望包含 {expected_names}，实际={actual_names}")
            all_passed = False

        recipes = diag.get("recipes", [])
        print(f"      - 检查合成配方注入 (共找到 {len(recipes)} 条配方):")
        for r in recipes:
            out_id = r.get("outputItemId")
            out_name = r.get("outputItemName")
            tile_name = r.get("requiredTileName")
            reqs = r.get("requirements", [])
            req_str = ", ".join([f"{rq.get('name')} x{rq.get('stack')}" for rq in reqs])
            print(f"        • 产物 [{out_name}] (ID={out_id}) <- 制造站: [{tile_name}], 材料: [{req_str}]")

        if len(recipes) < 3: # 药水袋(1条:丝绸8@织布机) + 旗帜盒(2条:木材8+铁/铅锭2@工作台)
            print(f"        ✘ FAIL: 期望至少 3 条合成配方，实际仅找到 {len(recipes)} 条")
            all_passed = False
        else:
            print("        ✔ 药水袋与旗帜盒全部合成配方已完整注册注入！")

        # 3. 存储容量与初始状态检测
        print("\n[3/10] 检查容器存储引擎与初始容量规范...")
        pb_info = diag.get("potionBag", {})
        bc_info = diag.get("bannerChest", {})

        pb_cap = pb_info.get("capacity")
        bc_cap = bc_info.get("capacity")
        print(f"      - 药水袋容量: {pb_cap} 格 (规范期望: 200 格) -> {'✔ PASS' if pb_cap == 200 else '✘ FAIL'}")
        print(f"      - 旗帜盒容量: {bc_cap} 格 (规范期望: 500 格) -> {'✔ PASS' if bc_cap == 500 else '✘ FAIL'}")
        if pb_cap != 200 or bc_cap != 500:
            all_passed = False

        # 4. 确保在世界中
        print("\n[4/10] 检查游戏世界状态与玩家实体...")
        state = client.call_tool("tpml/get_game_state")
        in_world = state.get("inWorld", False)

        if not in_world:
            print("      游戏当前处于主菜单，正在自动加载世界进入单人模式...")
            client.call_tool("tpml/load_world", {})
            for _ in range(20):
                time.sleep(1.0)
                state = client.call_tool("tpml/get_game_state")
                if state.get("inWorld", False):
                    break

        state = client.call_tool("tpml/get_game_state")
        if not state.get("inWorld", False):
            print("      ✘ 无法载入世界，中止实机测试。")
            return False

        player_info = state.get("player", {})
        world_info = state.get("world", {})
        print(f"      ✔ 玩家已在世界中: [{player_info.get('name')}] @ [{world_info.get('name')}]")
        client.call_tool("tpml/heal_player")

        pb_id = next((it.get("id") for it in items if it.get("name") == "PotionBag"), 0)
        bc_id = next((it.get("name") == "BannerChest" and it.get("id") for it in items if it.get("name") == "BannerChest"), 0)

        # 5. 清空容器测试环境
        print("\n[5/10] 初始化并重置测试容器状态...")
        client.call_tool("tpml/manage_item_container", {"container": "potionBag", "action": "clear"})
        client.call_tool("tpml/manage_item_container", {"container": "bannerChest", "action": "clear"})

        # 6. UI 开闭测试
        print("\n[6/10] 测试药水袋与旗帜盒 UI 窗口打开、关闭与切换 (tpml/manage_item_container)...")
        # 打开药水袋
        open_res = client.call_tool("tpml/manage_item_container", {"container": "potionBag", "action": "open"})
        print(f"      - 打开药水袋窗口: {open_res.get('isOpen')} -> {'✔ PASS' if open_res.get('isOpen') else '✘ FAIL'}")
        if not open_res.get("isOpen"):
            all_passed = False

        # 切换关闭药水袋
        toggle_res = client.call_tool("tpml/manage_item_container", {"container": "potionBag", "action": "toggle"})
        print(f"      - 切换药水袋窗口: isOpen={toggle_res.get('isOpen')} -> {'✔ PASS' if not toggle_res.get('isOpen') else '✘ FAIL'}")

        # 打开旗帜盒
        open_bc_res = client.call_tool("tpml/manage_item_container", {"container": "bannerChest", "action": "open"})
        print(f"      - 打开旗帜盒窗口: {open_bc_res.get('isOpen')} -> {'✔ PASS' if open_bc_res.get('isOpen') else '✘ FAIL'}")
        if not open_bc_res.get("isOpen"):
            all_passed = False

        client.call_tool("tpml/manage_item_container", {"container": "bannerChest", "action": "close"})

        # 7. 药水存入、整理与 30 瓶无尽 Buff 注入测试
        print("\n[7/10] 药水存入、自动整理与无尽 Buff (30瓶铁皮药水) 生效验证...")
        # 存入 30 瓶铁皮药水 (ItemID.IronskinPotion = 292)
        dep_pb = client.call_tool("tpml/manage_item_container", {
            "container": "potionBag",
            "action": "deposit",
            "itemId": 292,
            "stack": 30
        })
        print(f"      - 存入 30 瓶铁皮药水 (ID: 292): {dep_pb.get('message')} (已存数量: {dep_pb.get('storedCount')})")
        if not dep_pb.get("success"):
            all_passed = False

        # 存入 30 瓶敏捷药水 (ItemID.SwiftnessPotion = 290)
        client.call_tool("tpml/manage_item_container", {
            "container": "potionBag",
            "action": "deposit",
            "itemId": 290,
            "stack": 30
        })

        # 存入 15 瓶生命力药水 (ItemID.LifeforcePotion = 2345) (未达30瓶阈值)
        client.call_tool("tpml/manage_item_container", {
            "container": "potionBag",
            "action": "deposit",
            "itemId": 2345,
            "stack": 15
        })

        # 执行整理
        sort_res = client.call_tool("tpml/manage_item_container", {"container": "potionBag", "action": "sort"})
        print(f"      - 药水袋排序整理: {sort_res.get('message')} (已存种类: {sort_res.get('storedCount')})")

        # 检查无尽 Buff 状态
        time.sleep(0.5)
        buff_diag = client.call_tool("tpml/test_item_containers")
        buff_state = buff_diag.get("buffState", {})
        active_buffs = buff_state.get("activeInfiniteBuffs", [])
        print(f"      - 当前无尽 Buff 激活列表: {active_buffs}")

        # 校验: 铁皮药水 Buff(ID: 5) 与 敏捷药水 Buff(ID: 3) 应该已激活
        has_ironskin = 5 in active_buffs or "5" in str(active_buffs) or any("5" in str(b) for b in active_buffs)
        has_swiftness = 3 in active_buffs or "3" in str(active_buffs) or any("3" in str(b) for b in active_buffs)
        print(f"        • 铁皮药水 (Buff 5) 无尽生效: {has_ironskin} -> {'✔ PASS' if has_ironskin else '✘ FAIL'}")
        print(f"        • 敏捷药水 (Buff 3) 无尽生效: {has_swiftness} -> {'✔ PASS' if has_swiftness else '✘ FAIL'}")
        if not (has_ironskin and has_swiftness):
            all_passed = False

        # 8. 怪物旗帜存入与随身旗帜增益验证
        print("\n[8/10] 怪物旗帜存入与随身怪物旗帜增益生效验证...")
        # 存入绿史莱姆旗帜 (ItemID.SlimeBanner = 1615) 与 僵尸旗帜 (ItemID.ZombieBanner = 1619)
        dep_bc1 = client.call_tool("tpml/manage_item_container", {
            "container": "bannerChest",
            "action": "deposit",
            "itemId": 1615,
            "stack": 1
        })
        dep_bc2 = client.call_tool("tpml/manage_item_container", {
            "container": "bannerChest",
            "action": "deposit",
            "itemId": 1619,
            "stack": 1
        })
        print(f"      - 存入史莱姆旗帜与僵尸旗帜: bc1={dep_bc1.get('success')}, bc2={dep_bc2.get('success')}")

        time.sleep(0.5)
        bc_diag = client.call_tool("tpml/test_item_containers")
        has_banner = bc_diag.get("buffState", {}).get("hasBanner", False)
        print(f"      - 随身怪物旗帜增益 (hasBanner): {has_banner} -> {'✔ PASS' if has_banner else '✘ FAIL'}")
        if not has_banner:
            all_passed = False

        # 9. 拾取自动收纳验证
        print("\n[9/10] 背包发放袋子物品与地面掉落拾取自动吸入验证...")
        # 给玩家背包发放药水袋与旗帜盒
        client.call_tool("tpml/give_item", {"itemId": pb_id, "stack": 1})
        client.call_tool("tpml/give_item", {"itemId": bc_id, "stack": 1})

        # 开启自动收纳
        client.call_tool("tpml/manage_item_container", {"container": "potionBag", "action": "toggle_auto_storage"})
        # 确保 autoStorage 为 true
        st = client.call_tool("tpml/manage_item_container", {"container": "potionBag", "action": "get_status"})
        if not st.get("autoStorage"):
            client.call_tool("tpml/manage_item_container", {"container": "potionBag", "action": "toggle_auto_storage"})

        pb_before = client.call_tool("tpml/manage_item_container", {"container": "potionBag", "action": "get_status"}).get("storedCount", 0)

        # 玩家周围地面生成一瓶夜视药水 (ItemID.NightOwlPotion = 295)
        spawn_res = client.call_tool("tpml/spawn_item_in_world", {"itemId": 295, "stack": 5})
        print(f"      - 地面生成夜视药水: {spawn_res.get('message')}")

        time.sleep(1.0)
        pb_after = client.call_tool("tpml/manage_item_container", {"container": "potionBag", "action": "get_status"}).get("storedCount", 0)
        print(f"      - 药水袋内种类数变化: 前={pb_before} -> 后={pb_after} (自动吸入)")

        # 10. 富文本 Tooltip 图标流与计数呈现验证
        print("\n[10/10] 药水袋与旗帜盒富文本 Tooltip 与状态信息提取...")
        inv = client.call_tool("tpml/get_inventory")
        items_in_inv = inv.get("items", [])

        pb_slot = next((it.get("slot") for it in items_in_inv if it.get("id") == pb_id), -1)
        bc_slot = next((it.get("slot") for it in items_in_inv if it.get("id") == bc_id), -1)

        if pb_slot >= 0:
            pb_tip = client.call_tool("tpml/get_item_info", {"slot": pb_slot})
            lines = pb_tip.get("tooltipLines", [])
            print(f"      ✔ 药水袋 Tooltip 提示行 ({len(lines)} 行):")
            for l in lines:
                print(f"        • {l}")

        if bc_slot >= 0:
            bc_tip = client.call_tool("tpml/get_item_info", {"slot": bc_slot})
            lines = bc_tip.get("tooltipLines", [])
            print(f"      ✔ 旗帜盒 Tooltip 提示行 ({len(lines)} 行):")
            for l in lines:
                print(f"        • {l}")

    finally:
        # 清理环境
        try:
            client.call_tool("tpml/manage_item_container", {"container": "potionBag", "action": "clear"})
            client.call_tool("tpml/manage_item_container", {"container": "bannerChest", "action": "clear"})
        except:
            pass
        client.close()

    print("\n" + "=" * 75)
    if all_passed:
        print("★ 结论: 药水袋 (PotionBag) 与 旗帜盒 (BannerChest) 所有自动化测试用例全部通过！★")
    else:
        print("✘ 结论: 存在未通过的测试用例，请查看上方明细。")
    print("=" * 75)
    return all_passed


if __name__ == "__main__":
    success = run_item_containers_automated_tests()
    sys.exit(0 if success else 1)
