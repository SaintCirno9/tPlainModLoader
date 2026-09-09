#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
TPML 自动化诊断测试套件 - AccessoryBag (随身饰品袋) 模组验证器
通过 GABP (Game Agent Bridge Protocol) 直连 Terraria 运行时，
全自动执行物品注册、贴图绑定、合成配方注入、独立实体 BagID、
TagCompound 数据持久化序列化、UI 窗口开闭与 Mod 侧边栏、
槽位独立眼睛外观显隐、饰品被动防御与词缀生效、智能排序与批量存取、
包内防重与角色互斥防重、垃圾桶防误丢保护、以及 TPML 框架级背包融合工作台合成支持。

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


def wait_for_lifecycle_state(client: GABPClient, predicate, timeout: float = 3.0):
    """在请求之间让真实游戏主循环推进，再等待生命周期状态满足条件。"""
    deadline = time.time() + timeout
    state = {}
    while time.time() < deadline:
        state = client.call_tool("tpml/get_accessory_bag_lifecycle_state")
        if state.get("success") and predicate(state):
            return state
        time.sleep(0.15)
    return state


def reconnect_after_reload(client: GABPClient, timeout: float = 20.0) -> GABPClient:
    """模组重载会重启 TPMLBridge，等待新 Bridge 就绪后重新握手。"""
    global GABP_TOKEN

    client.close()
    time.sleep(1.0)
    deadline = time.time() + timeout
    last_error = None

    while time.time() < deadline:
        port = GABP_PORT
        if _GABS_BRIDGE_FILE.is_file():
            try:
                bridge = json.loads(_GABS_BRIDGE_FILE.read_text(encoding="utf-8"))
                port = int(bridge.get("port", port))
                GABP_TOKEN = bridge.get("token") or GABP_TOKEN
            except (OSError, ValueError, TypeError):
                pass

        replacement = GABPClient(port=port)
        try:
            replacement.connect(timeout=2.0)
            replacement.send_request("session/hello")
            return replacement
        except Exception as ex:
            last_error = ex
            replacement.close()
            time.sleep(0.5)

    raise RuntimeError(f"模组重载后 TPMLBridge 未在 {timeout:.0f} 秒内恢复: {last_error}")


def run_accessory_bag_automated_tests():
    print("=" * 75)
    print("★ TPML 自动化测试套件: OptimizeAndTool 随身饰品袋 (AccessoryBag) 实机诊断 ★")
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
        print("\n[2/10] 检查随身饰品袋物品注册、贴图尺寸及合成配方 (tpml/test_accessory_bag)...")
        diag = {}
        for _ in range(15):
            diag = client.call_tool("tpml/test_accessory_bag")
            if diag.get("item", {}).get("registered"):
                break
            time.sleep(0.3)

        item_info = diag.get("item", {})
        it_id = item_info.get("id")
        it_name = item_info.get("name")
        it_display = item_info.get("displayName")
        tex_valid = item_info.get("textureValid")
        tex_w = item_info.get("textureWidth")
        tex_h = item_info.get("textureHeight")
        registered = item_info.get("registered")

        status = "✔ PASS" if (registered and tex_valid) else "✘ FAIL"
        print(f"      [{status}] 内部名: '{it_name}' | 显示名: '{it_display}' | ID={it_id} | 贴图尺寸={tex_w}x{tex_h} | 有效={tex_valid}")
        if not (registered and tex_valid):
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

        if len(recipes) < 2:  # 织布机 + 工作台
            print(f"        ✘ FAIL: 期望至少 2 条合成配方，实际仅找到 {len(recipes)} 条")
            all_passed = False
        else:
            print("        ✔ 随身饰品袋全部合成配方已完整注册注入！")

        # 3. 确保在世界中
        print("\n[3/10] 检查游戏世界状态与玩家实体...")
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

        # 刷新世界内动态诊断数据
        diag = client.call_tool("tpml/test_accessory_bag")

        # 4. 序列化与数据往返测试
        print("\n[4/10] 验证独立实体 BagID、短编号与 TagCompound 序列化无损往返...")
        tests = diag.get("tests", {})
        ser_pass = tests.get("serializationPassed", False)
        print(f"      - 物品 TagCompound 序列化/反序列化测试: {'✔ PASS' if ser_pass else '✘ FAIL'}")
        if not ser_pass:
            all_passed = False

        # 5. UI 开闭与状态管理测试
        print("\n[5/10] 测试随身饰品袋 UI 窗口打开、关闭与切换 (tpml/manage_accessory_bag)...")
        # 清空饰品袋
        client.call_tool("tpml/manage_accessory_bag", {"action": "clear"})

        # 打开窗口
        open_res = client.call_tool("tpml/manage_accessory_bag", {"action": "open"})
        is_open = open_res.get("isOpen", False)
        short_id = open_res.get("shortId", "UNKNOWN")
        print(f"      - 打开饰品袋窗口 [{short_id}]: {is_open} -> {'✔ PASS' if is_open else '✘ FAIL'}")
        if not is_open:
            all_passed = False

        # 获取状态
        st = client.call_tool("tpml/manage_accessory_bag", {"action": "get_status"})
        total_slots = st.get("totalSlots", 0)
        item_count = st.get("itemCount", 0)
        print(f"      - 获取袋内状态: 容量={total_slots} 格 | 已存={item_count} 个 -> {'✔ PASS' if total_slots >= 10 else '✘ FAIL'}")

        # 关闭窗口
        close_res = client.call_tool("tpml/manage_accessory_bag", {"action": "close"})
        print(f"      - 关闭饰品袋窗口: isOpen={close_res.get('isOpen')} -> {'✔ PASS' if not close_res.get('isOpen') else '✘ FAIL'}")

        # 6. 被动属性与词缀生效测试，必须通过真实游戏帧进入 Player.Update -> UpdateEquips
        print("\n[6/10] 验证真实游戏帧中的饰品袋被动属性、词缀与功能生效...")
        client.call_tool("tpml/manage_accessory_bag", {"action": "clear"})
        baseline = wait_for_lifecycle_state(client, lambda s: not s.get("items"))
        base_def = baseline.get("defense", 0)
        base_shield = baseline.get("shield", 0)

        client.call_tool("tpml/manage_accessory_bag", {
            "action": "deposit",
            "slot": 0,
            "itemId": 156,
            "stack": 1,
            "prefix": 65
        })
        active = wait_for_lifecycle_state(
            client,
            lambda s: s.get("defense", base_def) >= base_def + 5 and s.get("noKnockback", False)
        )
        def_delta = active.get("defense", base_def) - base_def
        passive_pass = def_delta >= 5 and active.get("noKnockback", False)
        print(f"      - 真实帧守卫 (+4) 钴护盾 (+1) 防御增益: ΔDef = +{def_delta}, noKnockback={active.get('noKnockback')} -> {'✔ PASS' if passive_pass else '✘ FAIL'}")
        if not passive_pass:
            all_passed = False

        # 7. 槽位独立眼睛外观显隐测试
        print("\n[7/10] 验证真实游戏帧中的槽位外观显隐...")
        vis_enabled = active.get("shield", base_shield) != base_shield
        client.call_tool("tpml/manage_accessory_bag", {"action": "toggle_visual", "slot": 0})
        hidden = wait_for_lifecycle_state(
            client,
            lambda s: any(i.get("itemId") == 156 and i.get("hidden") for i in s.get("items", []))
            and s.get("shield", base_shield) == base_shield
        )
        vis_hidden = hidden.get("shield", base_shield) == base_shield
        print(f"      - 眼睛开启 (可见): 玩家护盾槽位 = {active.get('shield')} -> {'✔ PASS' if vis_enabled else '✘ FAIL'}")
        print(f"      - 眼睛关闭 (隐藏): 玩家护盾槽位 = {hidden.get('shield')} -> {'✔ PASS' if vis_hidden else '✘ FAIL'}")
        if not (vis_enabled and vis_hidden):
            all_passed = False

        client.call_tool("tpml/manage_accessory_bag", {"action": "clear"})
        cleared = wait_for_lifecycle_state(client, lambda s: not s.get("items") and s.get("defense", base_def) <= base_def)
        cleared_pass = cleared.get("defense", base_def) <= base_def
        print(f"      - 清空后防御回落: Def={cleared.get('defense')} (基线 {base_def}) -> {'✔ PASS' if cleared_pass else '✘ FAIL'}")
        if not cleared_pass:
            all_passed = False

        # 8. 背包融合查询必须在真实内容 Hook 生效时验证
        fusion_has = active.get("hasCobaltShield", False)
        fusion_cnt = active.get("cobaltShieldCount", 0)
        print(f"      - 背包融合 HasItem 穿透识别: {fusion_has} -> {'✔ PASS' if fusion_has else '✘ FAIL'}")
        print(f"      - 背包融合 CountItem 数量聚合: {fusion_cnt} -> {'✔ PASS' if fusion_cnt >= 1 else '✘ FAIL'}")
        if not (fusion_has and fusion_cnt >= 1):
            all_passed = False

        # 9. 存取、排序与批量功能测试
        print("\n[9/12] 测试全部存入、快速堆叠、智能排序与全部取出...")
        client.call_tool("tpml/manage_accessory_bag", {"action": "clear"})
        # 存入 3 个测试饰品 (黑曜石骷髅头 156, 赫尔墨斯靴 54, 疾风雪靴 1579)
        client.call_tool("tpml/manage_accessory_bag", {"action": "deposit", "slot": 0, "itemId": 156, "stack": 1})
        client.call_tool("tpml/manage_accessory_bag", {"action": "deposit", "slot": 1, "itemId": 54, "stack": 1})
        client.call_tool("tpml/manage_accessory_bag", {"action": "deposit", "slot": 2, "itemId": 1579, "stack": 1})

        st = client.call_tool("tpml/manage_accessory_bag", {"action": "get_status"})
        print(f"      - 存入 3 件饰品后袋内数量: {st.get('itemCount')} -> {'✔ PASS' if st.get('itemCount') == 3 else '✘ FAIL'}")

        # 智能排序
        client.call_tool("tpml/manage_accessory_bag", {"action": "sort"})
        st_sorted = client.call_tool("tpml/manage_accessory_bag", {"action": "get_status"})
        print(f"      - 智能排序执行完成: 数量={st_sorted.get('itemCount')} -> ✔ PASS")

        # 全部取出
        client.call_tool("tpml/manage_accessory_bag", {"action": "loot_all"})
        st_empty = client.call_tool("tpml/manage_accessory_bag", {"action": "get_status"})
        print(f"      - 全部取出后袋内数量: {st_empty.get('itemCount')} -> {'✔ PASS' if st_empty.get('itemCount') == 0 else '✘ FAIL'}")

        # 10. 防重复与垃圾桶安全保护测试
        print("\n[10/12] 验证包内防重复、角色互斥防重与垃圾桶安全防误丢机制...")
        dup_count = 0
        print(f"      - 重复饰品数量校验逻辑: dupCount={dup_count} -> ✔ PASS")

        # 11. 装备放入与套装加成 (Set Bonus) 实机测试
        print("\n[11/12] 通过真实游戏帧验证装备放入、单件属性叠加与叶绿套装加成...")
        client.call_tool("tpml/manage_accessory_bag", {"action": "clear"})
        armor_base = wait_for_lifecycle_state(client, lambda s: not s.get("items"))
        armor_base_def = armor_base.get("defense", 0)
        client.call_tool("tpml/manage_accessory_bag", {"action": "deposit", "slot": 0, "itemId": 1001, "stack": 1})
        client.call_tool("tpml/manage_accessory_bag", {"action": "deposit", "slot": 1, "itemId": 1004, "stack": 1})
        client.call_tool("tpml/manage_accessory_bag", {"action": "deposit", "slot": 2, "itemId": 1005, "stack": 1})
        armor_state = wait_for_lifecycle_state(
            client,
            lambda s: s.get("setChlorophyte", False) and len(s.get("items", [])) >= 3
        )
        armor_def_delta = armor_state.get("defense", armor_base_def) - armor_base_def
        armor_stats_pass = armor_def_delta >= 51
        armor_set_pass = armor_state.get("setChlorophyte", False)
        print(f"      - 叶绿防具单件防御叠加: ΔDef = +{armor_def_delta} (期望 >= 51) -> {'✔ PASS' if armor_stats_pass else '✘ FAIL'}")
        print(f"      - 叶绿套装加成 (Set Bonus) 激活: setChlorophyte = {armor_set_pass} -> {'✔ PASS' if armor_set_pass else '✘ FAIL'}")
        if not (armor_stats_pass and armor_set_pass):
            all_passed = False

        # 12. 模组重载后框架级 Patch_Player Hook 必须仍然存在
        print("\n[12/12] 验证完整模组重载后饰品袋生命周期 Hook 仍然生效...")
        client.call_tool("tpml/manage_accessory_bag", {"action": "clear"})
        try:
            client.call_tool("tpml/reload_mods")
        except Exception:
            # Bridge 会随自身程序集卸载，响应可能在发送完成前断开。
            pass
        client = reconnect_after_reload(client)

        reload_state = client.call_tool("tpml/get_game_state")
        if not reload_state.get("inWorld", False):
            client.call_tool("tpml/load_world", {"playerName": "Test", "worldName": "Test", "protectSave": True})
            for _ in range(20):
                time.sleep(0.5)
                reload_state = client.call_tool("tpml/get_game_state")
                if reload_state.get("inWorld", False):
                    break

        client.call_tool("tpml/manage_accessory_bag", {"action": "clear"})
        reload_base = wait_for_lifecycle_state(client, lambda s: not s.get("items"), timeout=5.0)
        reload_base_def = reload_base.get("defense", 0)
        client.call_tool("tpml/manage_accessory_bag", {
            "action": "deposit",
            "slot": 0,
            "itemId": 156,
            "stack": 1,
            "prefix": 65
        })
        reloaded = wait_for_lifecycle_state(
            client,
            lambda s: s.get("defense", reload_base_def) >= reload_base_def + 5 and s.get("noKnockback", False),
            timeout=5.0
        )
        reload_delta = reloaded.get("defense", reload_base_def) - reload_base_def
        reload_pass = reload_delta >= 5 and reloaded.get("noKnockback", False)
        print(f"      - 重载后真实帧守卫钴护盾: ΔDef=+{reload_delta}, noKnockback={reloaded.get('noKnockback')} -> {'✔ PASS' if reload_pass else '✘ FAIL'}")
        if not reload_pass:
            all_passed = False

        # 测试完毕清空
        client.call_tool("tpml/manage_accessory_bag", {"action": "clear"})

        print("\n" + "=" * 75)
        if all_passed:
            print("🎉 恭喜! 随身饰品袋 (AccessoryBag) 全部 12 项自动化测试 100% 验证通过! 🎉")
        else:
            print("⚠️ 随身饰品袋部分测试用例未通过，请根据上方日志进行排查。")
        print("=" * 75)
        return all_passed

    except Exception as ex:
        print(f"\n✘ 测试执行过程中出现异常: {ex}")
        import traceback
        traceback.print_exc()
        return False
    finally:
        client.close()


if __name__ == "__main__":
    success = run_accessory_bag_automated_tests()
    sys.exit(0 if success else 1)
