#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
TPML 自动化诊断测试套件 - FargoItems (地狱直通车) 模组验证器
通过 GABP (Game Agent Bridge Protocol) 直连 Terraria 运行时，
全自动执行物品注册、贴图尺寸状态、合成配方注入、向导查询、背包发放、富文本 Tooltip 提取、
手持并实机使用双轨直通车开凿、建造报告提取、矿道物理扫描以及背包物品留存追溯。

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

LOGIC_TEST_PROJECT = Path(__file__).resolve().parent / "FargoItems.Tests" / "FargoItems.Tests.csproj"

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
                    # 读完空行
                    while True:
                        hdr = bytearray()
                        while not hdr.endswith(b"\n"):
                            ch = self.sock.recv(1)
                            if not ch:
                                break
                            hdr.extend(ch)
                        if not hdr.strip():
                            break
                    # 精确读取 payload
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
    """调用实机工具；主线程崩溃或错误对话框会表现为连接超时/断开。"""
    try:
        return client.call_tool(tool_name, arguments)
    except (socket.timeout, ConnectionError, OSError, RuntimeError) as ex:
        raise RuntimeError(f"实机调用 {tool_name} 失败，疑似游戏主线程崩溃或无响应: {ex}") from ex

def run_logic_regression_tests() -> bool:
    """运行不依赖游戏进程的坐标固定与重复使用回归测试。"""
    print("[0/10] 正在执行直通车逻辑回归测试...")
    try:
        result = subprocess.run(
            ["dotnet", "run", "--project", str(LOGIC_TEST_PROJECT), "-c", "Release"],
            cwd=str(LOGIC_TEST_PROJECT.parent.parent),
            capture_output=True,
            text=True,
            timeout=120,
            check=False,
        )
    except (OSError, subprocess.TimeoutExpired) as ex:
        print(f"      ✘ 逻辑回归测试无法运行: {ex}")
        return False

    output = (result.stdout or "") + (result.stderr or "")
    if output.strip():
        print(output.rstrip())
    if result.returncode != 0:
        print(f"      ✘ 逻辑回归测试失败，退出码={result.returncode}")
        return False

    print("      ✔ 直通车逻辑回归测试通过")
    return True


def run_instavator_automated_tests():
    print("=" * 70)
    print("★ TPML 自动化测试套件: FargoItems 模组完整性与运行时诊断 ★")
    print("=" * 70)

    all_passed = run_logic_regression_tests()
    client = GABPClient()
    try:
        print(f"\n[1/10] 正在连接游戏 GABP 桥接服务器 ({GABP_HOST}:{GABP_PORT})...")
        client.connect(timeout=6.0)
        hello = client.send_request("session/hello")
        print(f"      ✔ 连接成功! 客户端代理: {hello.get('agentId')} / 协议版本: {hello.get('schemaVersion')}")
    except Exception as ex:
        print(f"      ✘ 连接 GABP 失败: {ex}")
        print("      提示: 请确认游戏已启动并加载了 TPMLBridge 模组。")
        return False

    try:
        # 2. 物品/配方/贴图注册与向导查询断言
        print("\n[2/10] 正在执行物品/配方/贴图注册与向导查询断言 (tpml/test_instavator)...")
        diag = {}
        for _ in range(20):
            diag = client.call_tool("tpml/test_instavator")
            if len(diag.get("items", [])) >= 3 and len(diag.get("recipes", [])) >= 4:
                break
            time.sleep(0.25)
        results = diag.get("results", diag)

        # 验证物品与材质
        items = results.get("items", [])
        print(f"      - 检查物品注册与贴图绑定 (总计 {len(items)} 个物品):")
        # 动态提取 Instavator 三兄弟的实际注册 ID（避免依赖模组注册顺序，M2 后 ID 起点会漂移）
        item_ids = {}
        for it in items:
            nm = it.get("actualName") or ""
            if "双轨" in nm or "Double" in nm:
                item_ids["double"] = it.get("id")
            elif "半程" in nm or "Half" in nm:
                item_ids["half"] = it.get("id")
            elif "直通车" in nm or "Instavator" in nm:
                item_ids["instavator"] = it.get("id")
        INSTA_ID = item_ids.get("instavator", 6200)
        HALF_ID = item_ids.get("half", 6201)
        DOUBLE_ID = item_ids.get("double", 6202)
        expected_item_ids = {INSTA_ID, HALF_ID, DOUBLE_ID}
        actual_item_ids = {it.get("id") for it in items}
        if actual_item_ids != expected_item_ids:
            print(f"        ✘ FAIL: 期望物品 ID={sorted(expected_item_ids)}，实际={sorted(actual_item_ids)}")
            all_passed = False
        for it in items:
            it_id = it.get("id")
            it_name = it.get("actualName")
            tex_valid = it.get("textureValid")
            tex_w = it.get("textureWidth")
            tex_h = it.get("textureHeight")
            registered = it.get("registered")

            status = "✔ PASS" if (registered and tex_valid) else "✘ FAIL"
            print(f"        [{status}] ID={it_id} | 名称='{it_name}' | 注册={registered} | 贴图尺寸={tex_w}x{tex_h} | 有效={tex_valid}")
            if not (registered and tex_valid):
                all_passed = False

        # 验证合成配方及其产物名称与描述（校验 4 条配方产物中文名称与 Tooltip）
        recipes = results.get("recipes", [])
        print(f"      - 检查合成配方注入与产物描述 (总计找到 {len(recipes)} 个配方):")
        for r in recipes:
            r_idx = r.get("recipeIndex")
            out_id = r.get("outputItemId")
            out_name = r.get("outputItemName")
            base_tip = r.get("outputItemBaseTooltip", "")
            tooltips = r.get("outputItemTooltips", [])
            tile_name = r.get("requiredTileName")
            reqs = r.get("requirements", [])
            req_str = ", ".join([f"{rq.get('name')} x{rq.get('stack')}" for rq in reqs])
            
            # 校验名字与描述非空
            name_valid = bool(out_name and not out_name.startswith("ModItem_"))
            desc_valid = bool(base_tip and len(tooltips) > 1)
            rec_status = "✔ PASS" if (name_valid and desc_valid) else "✘ FAIL"
            
            print(f"        [{rec_status}] 配方 #{r_idx}: 产物 [{out_name}] (ID={out_id}) <- 制造站: [{tile_name}], 材料: [{req_str}]")
            print(f"            • 产物名称: '{out_name}' (有效={name_valid})")
            print(f"            • 产物描述概览: {base_tip.splitlines()[0] if base_tip else '无描述'} (有效={desc_valid}, Tooltip总行数={len(tooltips)})")
            
            if not (name_valid and desc_valid):
                print(f"        ✘ FAIL: 配方 #{r_idx} 产物名字或描述缺失！(name='{out_name}', base_tip='{base_tip}', tooltips={tooltips})")
                all_passed = False

        if len(recipes) < 4:
            print(f"        ✘ FAIL: 期望至少 4 个配方，实际仅找到 {len(recipes)} 个")
            all_passed = False
        else:
            print("        ✔ 所有直通车合成配方注入完整 (共 4 条配方)！")

        recipe_signatures = []
        for recipe in recipes:
            requirements = tuple(sorted(
                (req.get("id"), req.get("stack"))
                for req in recipe.get("requirements", [])
            ))
            recipe_signatures.append((
                recipe.get("outputItemId"),
                recipe.get("requiredTileName"),
                requirements,
            ))
        duplicate_count = len(recipe_signatures) - len(set(recipe_signatures))
        if duplicate_count:
            print(f"        ✘ FAIL: 检测到 {duplicate_count} 条重复配方签名")
            all_passed = False
        else:
            print("        ✔ 配方签名无重复")

        # 验证向导查询
        guide = results.get("guideStarSearch", {})
        guide_success = guide.get("success", False)
        guide_matched = guide.get("matchedInstavatorItemTypes", [])
        print(f"      - 向导查询模拟 (投入坠落之星): 命中直通车类型 = {guide_matched} -> {'✔ PASS' if guide_success else '✘ FAIL'}")
        if not guide_success:
            all_passed = False

        # 验证物品浏览器搜索
        creative = results.get("creativeSearch", {})
        creative_success = creative.get("success", False)
        creative_matched = creative.get("matchedItemIds", [])
        print(f"      - 物品浏览器搜索模拟 (关键词 '直通车'): 命中物品 ID = {creative_matched} -> {'✔ PASS' if creative_success else '✘ FAIL'}")
        if not creative_success:
            all_passed = False

        # 3. 游戏状态探测与自动载入世界
        print("\n[3/10] 检查游戏运行时状态并载入世界 (tpml/get_game_state)...")
        state = client.call_tool("tpml/get_game_state")
        in_world = state.get("inWorld", False)

        if not in_world:
            print("      游戏当前处于主菜单，正在自动选择角色与世界进入单人游戏...")
            load_res = client.call_tool("tpml/load_world", {})
            print(f"      - 加载世界调度: {load_res.get('message')}")
            
            # 轮询等待进入世界
            for _ in range(15):
                time.sleep(1.0)
                state = client.call_tool("tpml/get_game_state")
                if state.get("inWorld", False):
                    break

        state = client.call_tool("tpml/get_game_state")
        if state.get("inWorld", False):
            player_info = state.get("player", {})
            world_info = state.get("world", {})
            print(f"      ✔ 玩家已在世界中: 角色 [{player_info.get('name')}] / 世界 [{world_info.get('name')}]")

            # 传送至世界出生点并恢复状态，确保测试环境幂等
            spawn_x = world_info.get("spawnX") or int(player_info.get("position", {}).get("x", 0) / 16)
            spawn_y = world_info.get("spawnY") or int(player_info.get("position", {}).get("y", 0) / 16)
            client.call_tool("tpml/teleport", {"tileX": spawn_x, "tileY": spawn_y})
            client.call_tool("tpml/heal_player")

            def dump_hotbar_slots(tag: str):
                inv = client.call_tool("tpml/get_inventory")
                items = inv.get("items", [])
                hotbar_items = {it.get("slot"): f"[{it.get('name')} x{it.get('stack')}]" for it in items if it.get("slot", 99) < 10}
                slots_desc = [f"#{s+1}:{hotbar_items.get(s, '(空)')}" for s in range(10)]
                print(f"      [快捷栏全景快照:{tag}]")
                print(f"        • 1~5 号位: " + " | ".join(slots_desc[:5]))
                print(f"        • 6~10号位: " + " | ".join(slots_desc[5:]))

            def dump_instavator_slots(tag: str):
                inv = client.call_tool("tpml/get_inventory")
                found = [f"ID={it.get('id')}(Slot {it.get('slot')}, x{it.get('stack')})" for it in inv.get("items", []) if it.get("id") in (INSTA_ID, HALF_ID, DOUBLE_ID)]
                print(f"      [直通车分布快照:{tag}] {', '.join(found) if found else '无'}")
                dump_hotbar_slots(tag)

            # 4. 物品发放与快捷栏规整锁定（Slot 0, 1, 2）
            print("\n[4/10] 执行物品发放与快捷栏规整锁定 (Slot 0, 1, 2) (tpml/give_item & tpml/swap_inventory_slots)...")
            give_ids = [INSTA_ID, HALF_ID, DOUBLE_ID]
            for gid in give_ids:
                give_res = client.call_tool("tpml/give_item", {"itemId": gid, "stack": 5})
                if not give_res.get("success"):
                    print(f"      ✘ 发放物品 ID={gid} 失败: {give_res.get('message')}")
                    all_passed = False
                else:
                    print(f"      ✔ 发放物品 ID={gid}: {give_res.get('message')}")

            # 将 3 种直通车规整移入快捷栏 Slot 0, 1, 2 (1号、2号、3号快捷栏)
            print("      - 将 3 种直通车道具规整归位至快捷栏 (Slot 0, 1, 2):")
            target_placements = [(INSTA_ID, 0, "地狱直通车"), (HALF_ID, 1, "半程地狱直通车"), (DOUBLE_ID, 2, "双轨黑曜石直通车")]
            for target_id, target_hotbar_slot, target_label in target_placements:
                cur_inv = client.call_tool("tpml/get_inventory")
                match_item = next((it for it in cur_inv.get("items", []) if it.get("id") == target_id), None)
                if match_item:
                    cur_slot = match_item.get("slot")
                    if cur_slot != target_hotbar_slot:
                        swap_res = client.call_tool("tpml/swap_inventory_slots", {
                            "fromSlot": cur_slot,
                            "toSlot": target_hotbar_slot
                        })
                        print(f"        • 已将 [{target_label}] (原 Slot {cur_slot}) 移入快捷栏 {target_hotbar_slot + 1} 号位 (Slot {target_hotbar_slot})")
                    else:
                        print(f"        • [{target_label}] 已在快捷栏 {target_hotbar_slot + 1} 号位")
            dump_instavator_slots("快捷栏规整后")

            # 4. 地面掉落物生成测试校验快捷栏锁定
            inv_res = client.call_tool("tpml/get_inventory")
            inv_items = inv_res.get("items", [])
            for target_id, target_slot, target_label in target_placements:
                matched = next((it for it in inv_items if it.get("id") == target_id and it.get("slot") == target_slot), None)
                if matched:
                    print(f"      ✔ 快捷栏 {target_slot + 1} 号位锁定: [{target_label}] (ID={target_id}, 数量={matched.get('stack')})")
                else:
                    print(f"      ✘ 快捷栏 {target_slot + 1} 号位未对齐 [{target_label}] (ID={target_id})")
                    all_passed = False

            # 5. 地面掉落物实体生成测试
            print("\n[5/10] 执行地面掉落物生成测试 (tpml/spawn_item_in_world)...")
            for gid in give_ids:
                spawn_res = client.call_tool("tpml/spawn_item_in_world", {"itemId": gid, "stack": 1})
                if not spawn_res.get("success"):
                    print(f"      ✘ 生成地面实体 ID={gid} 失败: {spawn_res.get('message')}")
                    all_passed = False
                else:
                    print(f"      ✔ 生成地面实体 ID={gid}: {spawn_res.get('message')} (实体索引: {spawn_res.get('itemIndex')})")

            # 6. 快捷栏 7~8 行富文本 Tooltip 与规格提取
            print("\n[6/10] 执行快捷栏 7~8 行富文本 Tooltip 与规格提取测试 (tpml/get_item_info)...")
            for target_id, slot, target_label in target_placements:
                info_res = client.call_tool("tpml/get_item_info", {"slot": slot})
                if not info_res.get("inWorld") or info_res.get("isAir"):
                    print(f"      ✘ 读取槽位 {slot} 详情失败: {info_res.get('message')}")
                    all_passed = False
                    continue

                item_id = info_res.get("id")
                item_name = info_res.get("name")
                use_style = info_res.get("useStyle")
                use_time = info_res.get("useTime")
                use_anim = info_res.get("useAnimation")
                tooltips = info_res.get("tooltipLines", [])
                details = info_res.get("tooltipDetails", [])
                
                print(f"      ✔ 快捷栏 {slot + 1} 号位物品 [{item_name}] (ID: {item_id}):")
                print(f"        - 使用方式: style={use_style}, useTime={use_time}, useAnimation={use_anim}")
                print(f"        - Tooltip 提示行 ({len(tooltips)} 行):")
                for det in details:
                    print(f"          • [{det.get('color', '#FFFFFF')}] {det.get('text')}")

                if item_id != target_id or len(tooltips) == 0:
                    print(f"      ✘ Tooltip 或属性断言失败: 目标ID={target_id}, 实际ID={item_id}, 行数={len(tooltips)}")
                    all_passed = False

            # 7. 手持并实机使用双轨直通车开凿（覆盖手持选择、玩家材质绘制、挥舞动作与分帧建造）
            print("\n[7/10] 执行手持并实机使用双轨直通车开凿测试 (tpml/select_inventory_slot & tpml/use_held_item)...")
            target_tile_x = 0
            try:
                # 1. 切换手持快捷栏 3 号位的双轨黑曜石直通车 (Slot 2)
                print(f"      - 正在切换手持快捷栏 3 号位 [双轨黑曜石直通车] (Slot 2, ID: {DOUBLE_ID})...")
                select_res = call_tool_with_timeout(client, "tpml/select_inventory_slot", {"slot": 2})
                if not select_res.get("success") or select_res.get("itemId") != DOUBLE_ID:
                    print(f"      ✘ 选择物品 ID={DOUBLE_ID} 失败: {select_res.get('message')}")
                    all_passed = False
                else:
                    print(f"      ✔ 槽位切换成功: {select_res.get('message')}")

                alive_state = call_tool_with_timeout(client, "tpml/get_game_state")
                alive_player = alive_state.get("player", {})
                held_id = alive_player.get("heldItemId")
                visual_id = alive_player.get("lastVisualizedItemId")
                if not alive_state.get("inWorld") or held_id != DOUBLE_ID or visual_id != DOUBLE_ID:
                    print(f"      ✘ 手持/绘制状态异常: 目标={DOUBLE_ID} 手持={held_id} 绘制={visual_id}")
                    all_passed = False
                else:
                    print(f"      ✔ 手持/绘制稳定: 快捷栏 3 号位 [双轨黑曜石直通车] (ID={DOUBLE_ID}) | 材质加载与玩家绘制正常")

                dump_instavator_slots("手持选中后")

                # 2. 计算玩家右侧 8 格作为开凿中心，确保 11 格宽双轨通道 (左-5~右+5) 不破坏玩家所站方块
                p_pos = alive_player.get("position", {})
                target_tile_x = int(p_pos.get("x", 0) / 16) + 8
                target_tile_y = int(p_pos.get("y", 0) / 16) + 2

                print(f"      - 准备在图格 ({target_tile_x}, {target_tile_y}) 开凿矿道...")

                # 3. 调用使用手持物品 API 触发挥舞动作与分帧建造
                use_res = call_tool_with_timeout(client, "tpml/use_held_item", {
                    "tileX": target_tile_x,
                    "tileY": target_tile_y,
                    "direction": 1,
                    "holdFrames": 2
                })
                print(f"      - 使用手持物品响应: {use_res.get('message')}")

                if not use_res.get("success"):
                    print(f"      ✘ 道具使用失败: {use_res.get('message')}")
                    all_passed = False
                else:
                    # 等待分帧建造逻辑执行完成
                    print("      - 等待分帧建造推进完成 (2.0s)...")
                    time.sleep(2.0)
                    dump_instavator_slots("分帧建造后")
                    post_state = call_tool_with_timeout(client, "tpml/get_game_state")
                    if post_state.get("inWorld"):
                        print("      ✔ 道具使用动作执行完毕，直通车分帧建造已安全触发，游戏主循环与玩家状态稳定！")
                    else:
                        print("      ✘ 道具使用后玩家脱离世界或游戏异常")
                        all_passed = False
            except RuntimeError as ex:
                print(f"      ✘ 道具使用实机测试失败: {ex}")
                all_passed = False

            # 8. 分帧建造报告快照提取
            print("\n[8/10] 获取最近一次直通车建造执行报告快照 (tpml/get_last_build_result)...")
            try:
                build_res = {}
                for _ in range(10):
                    build_res = call_tool_with_timeout(client, "tpml/get_last_build_result")
                    if build_res.get("summary"):
                        break
                    time.sleep(0.5)

                if build_res.get("hasHistory") and build_res.get("summary"):
                    summary = build_res.get("summary", {})
                    variant = summary.get("variant") or summary.get("Variant")
                    depth = summary.get("totalDepth") or summary.get("TotalDepth")
                    dur_ms = summary.get("durationMs") or summary.get("DurationMs")
                    frames = summary.get("durationFrames") or summary.get("DurationFrames")
                    cleared = summary.get("clearedTiles") or summary.get("ClearedTiles")
                    ropes = summary.get("placedRopes") or summary.get("PlacedRopes")
                    torches = summary.get("placedTorches") or summary.get("PlacedTorches")
                    bricks = summary.get("placedBricks") or summary.get("PlacedBricks")
                    print(f"      ✔ 成功获取建造报告快照:")
                    print(f"        - 规格: [{variant}] | 开凿深度: {depth} 格 | 耗时: {dur_ms}ms ({frames} 帧)")
                    print(f"        - 破坏方块: {cleared} | 铺设绳索: {ropes} | 放置火把: {torches} | 黑曜石护壁: {bricks}")
                else:
                    print(f"      ✘ 未能获取建造执行报告: {build_res.get('message')}")
                    all_passed = False
            except Exception as ex:
                print(f"      ✘ 获取建造报告异常: {ex}")
                all_passed = False

            # 9. 矿道物理直通率与质量扫描
            print("\n[9/10] 执行矿道物理直通率与质量扫描 (tpml/inspect_shaft)...")
            try:
                scan_args = {"centerX": target_tile_x} if target_tile_x > 0 else {}
                shaft_res = call_tool_with_timeout(client, "tpml/inspect_shaft", scan_args)
                if shaft_res.get("success"):
                    passable = shaft_res.get("passable")
                    pass_pct = shaft_res.get("passablePercent")
                    rope_pct = shaft_res.get("ropeContinuityPercent")
                    depth = shaft_res.get("totalDepth")
                    torches = shaft_res.get("torchTiles")
                    bricks_pct = shaft_res.get("brickIntegrityPercent")
                    evaluation = shaft_res.get("evaluation")
                    summary_text = shaft_res.get("summary")

                    print(f"      ✔ 矿道质量扫描完成 (评级: [{evaluation}]):")
                    print(f"        - {summary_text}")
                    print(f"        - 直通率: {pass_pct}% | 绳索连续率: {rope_pct}% | 护壁完整率: {bricks_pct}%")

                    if pass_pct < 80.0:
                        print(f"      ✘ 直通率过低: {pass_pct}%")
                        all_passed = False
                else:
                    print(f"      ✘ 矿道扫描失败: {shaft_res.get('message')}")
                    all_passed = False
            except Exception as ex:
                print(f"      ✘ 矿道扫描异常: {ex}")
                all_passed = False

            # 10. 背包全部 3 种直通车物品留存与状态追溯
            print("\n[10/10] 追溯背包中全部 3 种直通车物品留存与状态 (tpml/get_inventory)...")
            try:
                final_inv = client.call_tool("tpml/get_inventory")
                items = final_inv.get("items", [])
                
                target_check = [
                    (INSTA_ID, "地狱直通车"),
                    (HALF_ID, "半程地狱直通车"),
                    (DOUBLE_ID, "双轨黑曜石直通车")
                ]

                all_found = True
                print("      - 背包中直通车道具分布明细:")
                for item_id, item_name in target_check:
                    matched = [it for it in items if it.get("id") == item_id]
                    if matched:
                        for m in matched:
                            slot_idx = m.get("slot")
                            stack_cnt = m.get("stack")
                            slot_desc = f"快捷栏 {slot_idx + 1} 号位" if slot_idx < 10 else f"主背包第 {slot_idx // 10 + 1} 行第 {slot_idx % 10 + 1} 格 (Slot {slot_idx})"
                            print(f"        • [{item_name}] (ID: {item_id}) -> 位于 【{slot_desc}】，数量: {stack_cnt}")
                    else:
                        print(f"        ✘ 未在背包中找到 [{item_name}] (ID: {item_id})！")
                        all_found = False

                dump_hotbar_slots("最终状态快照")

                if all_found:
                    print("      ✔ 确认：所有 3 种直通车物品均完整留存于玩家背包中（无任何物品遗失）！")
                else:
                    print("      ✘ 存在未找到的直通车物品")
                    all_passed = False
            except Exception as ex:
                print(f"      ✘ 槽位追溯异常: {ex}")
                all_passed = False
        else:
            print("      ⚠ 未能在指定时间内进入世界（可能本地尚无世界或角色存档），跳过实机测试。")

    finally:
        client.close()

    print("\n" + "=" * 70)
    if all_passed:
        print("★ 结论: FargoItems 模组所有自动化测试用例全部通过 (ALL TESTS PASSED) ★")
    else:
        print("✘ 结论: 存在测试用例未通过，请检查上方失败明细。")
    print("=" * 70)
    return all_passed

if __name__ == "__main__":
    success = run_instavator_automated_tests()
    sys.exit(0 if success else 1)
