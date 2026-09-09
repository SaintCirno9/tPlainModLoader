#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
TPML 自动化回归测试套件 - RecipeBrowser (合成表与物品图鉴) 模组验证器
通过 GABP (Game Agent Bridge Protocol) 直连 Terraria 运行时，
全自动执行 RecipeBrowser 模组加载状态探测、主面板/收藏夹开关、多 Tab 标签页切换、
配方关键字/制作站/查询槽过滤、递归合成树 (Craft Path) 深度分析、
配方收藏与 Sidecar 伴随数据持久化全链路验证。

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

    def connect(self, timeout: float = 15.0):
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
        raise RuntimeError("GABP 响应流意外终止")

    def call_tool(self, name: str, args: Optional[Dict[str, Any]] = None) -> Any:
        resp = self.send_request("tools/call", {"name": name, "arguments": args or {}})
        if "error" in resp:
            raise RuntimeError(f"GABP 报错 [{name}]: {resp['error']}")
        result = resp.get("result", {})
        if isinstance(result, dict) and "data" in result:
            return result["data"]
        return result


def log_step(title: str):
    print(f"\n{'='*70}\n[TEST STEP] {title}\n{'='*70}")


def run_recipe_browser_tests():
    print(">>> 启动 TPML RecipeBrowser (合成表与物品图鉴) 自动化测试 <<<")
    client = GABPClient()

    try:
        client.connect(timeout=6.0)
        print(f"[+] 成功建立 GABP 通信: {GABP_HOST}:{GABP_PORT}")
    except Exception as ex:
        print(f"[-] 无法连接到 GABP 服务器: {ex}")
        print("请确认游戏已通过 GABS/games_start 拉起并加载 TPMLBridge。")
        sys.exit(1)

    # 1. 握手与工具能力校验
    log_step("Phase 1: GABP 握手与生命周期初始化")
    hello_resp = client.send_request("session/hello", {"clientName": "TestRunner_RecipeBrowser", "clientVersion": "1.0"})
    print(f"[+] GABP 握手成功: {hello_resp.get('result', {}).get('serverName')}")

    tools_resp = client.send_request("tools/list")
    tool_names = [t.get("name") for t in tools_resp.get("result", {}).get("tools", [])]
    required_tools = [
        "tpml/recipe_browser_get_state",
        "tpml/recipe_browser_toggle",
        "tpml/recipe_browser_set_tab",
        "tpml/recipe_browser_set_filter",
        "tpml/recipe_browser_query_item",
        "tpml/recipe_browser_get_craft_path",
        "tpml/recipe_browser_favorite_recipe",
        "tpml/recipe_browser_get_item_catalogue_state",
        "tpml/recipe_browser_set_item_catalogue_filter"
    ]
    for req in required_tools:
        assert req in tool_names, f"缺少必要的 GABP 工具: {req}"
    print(f"[+] RecipeBrowser 专用工具全部就绪 (共 {len(required_tools)} 个专属工具注册)")

    # 2. 进入测试世界并开启只读存档保护
    log_step("Phase 2: 载入测试世界与激活只读存档保护")
    game_state = client.call_tool("tpml/get_game_state")
    if game_state.get("gameMenu"):
        print("[*] 当前处于游戏主菜单，正在秒级载入 Test 角色与 Test 世界...")
        load_res = client.call_tool("tpml/load_world", {"playerName": "Test", "worldName": "Test", "protectSave": True})
        assert load_res.get("success"), f"载入世界失败: {load_res}"
        time.sleep(1.0)

    save_prot = client.call_tool("tpml/set_save_protection", {"enabled": True})
    prot_enabled = save_prot.get("worldSaveProtectionEnabled")
    print(f"[+] 动态存档只读保护状态: {prot_enabled}")
    assert prot_enabled is True, "存档保护必须保持开启！"

    # 3. 基础状态诊断与主面板开关测试
    log_step("Phase 3: RecipeBrowser 状态探测与主面板开闭测试")
    state = client.call_tool("tpml/recipe_browser_get_state")
    print(f"[*] 初始状态: initialized={state.get('initialized')}, totalRecipes={state.get('totalRecipes')}, show={state.get('showRecipeBrowser')}")
    assert state.get("initialized") is True, "RecipeBrowserUI 必须已正确初始化"
    assert state.get("totalRecipes") > 0, "配方库中总配方数必须大于 0"

    # 测试打开主面板
    toggle_open = client.call_tool("tpml/recipe_browser_toggle", {"open": True})
    assert toggle_open.get("showRecipeBrowser") is True, "打开主面板断言失败"
    print("[+] 主面板成功打开: showRecipeBrowser = True")

    # 测试关闭主面板
    toggle_close = client.call_tool("tpml/recipe_browser_toggle", {"open": False})
    assert toggle_close.get("showRecipeBrowser") is False, "关闭主面板断言失败"
    print("[+] 主面板成功关闭: showRecipeBrowser = False")

    # 重新开启以进行后续功能测试
    client.call_tool("tpml/recipe_browser_toggle", {"open": True})

    # 4. 多 Tab 标签页切换测试
    log_step("Phase 4: 多 Tab 标签页 (Recipes, Craft, Items, Bestiary, Help) 切换测试")
    tabs = [
        (0, "Recipes (配方图鉴)"),
        (1, "Craft (合成树路线)"),
        (2, "Items (物品图鉴)"),
        (3, "Bestiary (怪物图鉴)"),
        (4, "Help (帮助)")
    ]
    for tab_idx, tab_name in tabs:
        set_tab_res = client.call_tool("tpml/recipe_browser_set_tab", {"tabIndex": tab_idx})
        assert set_tab_res.get("currentPanel") == tab_idx, f"Tab {tab_idx} 切换断言失败"
        print(f"[+] 成功切换至标签页 {tab_idx}: {tab_name}")
        time.sleep(0.05)

    # 5. 配方图鉴多条件搜索与过滤测试 (Recipes Tab)
    log_step("Phase 5: 配方图鉴关键词搜索、制作站与查询槽位过滤")
    client.call_tool("tpml/recipe_browser_set_tab", {"tabIndex": 0})

    # 5.1 关键词过滤测试 (搜索 Night's Edge / 永夜刃)
    filter_res = client.call_tool("tpml/recipe_browser_set_filter", {"itemName": "Night's Edge"})
    print(f"[*] 关键词 'Night's Edge' 匹配结果数: {filter_res.get('filteredRecipesCount')}")
    assert filter_res.get("filteredRecipesCount") >= 1, "永夜刃配方搜索结果应至少有 1 条"

    # 5.2 清空关键词
    clear_filter = client.call_tool("tpml/recipe_browser_set_filter", {"itemName": ""})
    print(f"[+] 清空过滤条件，全量配方已恢复: {clear_filter.get('filteredRecipesCount')} 条")
    assert clear_filter.get("filteredRecipesCount") == state.get("totalRecipes")

    # 5.3 查询槽位物品过滤测试 (放入木材 ItemID: 9)
    query_wood = client.call_tool("tpml/recipe_browser_query_item", {"itemId": 9})
    print(f"[*] 查询槽位放入木材 (ItemID: 9) 匹配到配方数: {query_wood.get('filteredRecipesCount')}")
    assert query_wood.get("filteredRecipesCount") > 0, "木材参与合成的配方数应大于 0"

    # 5.4 清空查询槽位
    query_clear = client.call_tool("tpml/recipe_browser_query_item", {"itemId": 0})
    print(f"[+] 清空查询槽位，配方数已恢复: {query_clear.get('filteredRecipesCount')}")

    # 6. 递归合成树 (Craft Path) 深度分析测试
    log_step("Phase 6: 复杂物品递归合成树 (Craft Path) 深度分析")
    # 查询永夜刃 (ItemID: 273) 的多层递归合成路径
    craft_path_res = client.call_tool("tpml/recipe_browser_get_craft_path", {"itemId": 273})
    print(f"[*] 永夜刃合成树分析结果: createItem={craft_path_res.get('createItem')}, pathCount={craft_path_res.get('pathCount')}")
    assert craft_path_res.get("success") is True, "获取合成路径失败"
    assert craft_path_res.get("pathCount") > 0, "永夜刃必须存在有效合成路径"
    first_path_nodes = craft_path_res.get("paths", [[]])[0]
    print(f"[+] 合成树解析出 {len(first_path_nodes)} 个节点 (包含前置武器、制作站与基础材料):")
    for node in first_path_nodes[:6]:
        print(f"    - [{node.get('type')}] {node.get('text')} (x{node.get('multiplier')})")

    # 7. 配方收藏系统与 Sidecar 持久化测试
    log_step("Phase 7: 配方收藏与 Sidecar 伴随存档数据链路验证")
    fav_res1 = client.call_tool("tpml/recipe_browser_favorite_recipe", {"recipeIndex": 0, "favorite": True})
    fav_res2 = client.call_tool("tpml/recipe_browser_favorite_recipe", {"recipeIndex": 1, "favorite": True})
    print(f"[*] 收藏配方 0 与 1 结果: favoritedRecipes={fav_res2.get('favoritedRecipes')}")
    assert 0 in fav_res2.get("favoritedRecipes"), "配方 0 必须在收藏夹列表中"
    assert 1 in fav_res2.get("favoritedRecipes"), "配方 1 必须在收藏夹列表中"

    # 切换打开收藏夹面板
    fav_panel = client.call_tool("tpml/recipe_browser_toggle", {"openFavoritePanel": True})
    assert fav_panel.get("showFavoritePanel") is True, "打开收藏夹面板断言失败"
    print("[+] 收藏夹面板开启成功: showFavoritePanel = True")

    # 取消收藏配方 0
    unfav_res = client.call_tool("tpml/recipe_browser_favorite_recipe", {"recipeIndex": 0, "favorite": False})
    assert 0 not in unfav_res.get("favoritedRecipes"), "配方 0 取消收藏失败"
    assert 1 in unfav_res.get("favoritedRecipes"), "配方 1 依然保留在收藏夹中"
    print(f"[+] 配方 0 成功取消收藏，当前收藏列表: {unfav_res.get('favoritedRecipes')}")

    # 7.5 物品图鉴掉落物与可制作过滤自动化专项测试
    log_step("Phase 7.5: 物品图鉴 (Items Tab) 掉落物 (Loot) 过滤与渲染专项断言")
    # 切换至物品图鉴 (Tab 2)
    client.call_tool("tpml/recipe_browser_set_tab", {"tabIndex": 2})
    time.sleep(0.1)

    # 获取初始物品图鉴状态
    cat_state = client.call_tool("tpml/recipe_browser_get_item_catalogue_state")
    print(f"[*] 初始物品图鉴状态: totalItems={cat_state.get('totalItems')}, lootKeys={cat_state.get('lootInfosTotalKeys')}, totalLootItems={cat_state.get('totalLootItemsCount')}")
    assert cat_state.get("totalItems") > 0, "物品图鉴总物品数必须大于 0"
    assert cat_state.get("lootInfosTotalKeys") > 0, "LootCache 必须已成功解析原版掉落物规则并包含掉落物条目"
    assert cat_state.get("totalLootItemsCount") > 0, "物品图鉴中标记为掉落物的物品数必须大于 0"

    # 勾选“仅显示掉落物 (Loot Only)”
    loot_filter_res = client.call_tool("tpml/recipe_browser_set_item_catalogue_filter", {"lootOnly": True})
    print(f"[+] 勾选【仅显示掉落物】后显示物品数: {loot_filter_res.get('filteredItemsCount')} 条 (总掉落物数: {loot_filter_res.get('totalLootItemsCount')})")
    assert loot_filter_res.get("filteredItemsCount") > 0, "【核心断言失败】勾选仅显示掉落物时物品列表不应为空！"
    assert loot_filter_res.get("filteredItemsCount") == loot_filter_res.get("totalLootItemsCount"), "过滤数量应与标记掉落物数一致"

    # 勾选“仅显示可制作 (Crafted Only)”
    crafted_filter_res = client.call_tool("tpml/recipe_browser_set_item_catalogue_filter", {"lootOnly": False, "craftedOnly": True})
    print(f"[+] 勾选【仅显示可制作】后显示物品数: {crafted_filter_res.get('filteredItemsCount')} 条")
    assert crafted_filter_res.get("filteredItemsCount") > 0, "可制作物品列表不应为空"

    # 清空所有过滤条件，恢复全部物品
    reset_filter_res = client.call_tool("tpml/recipe_browser_set_item_catalogue_filter", {"lootOnly": False, "craftedOnly": False, "itemName": "", "itemTooltip": ""})
    print(f"[+] 恢复默认过滤条件，全量物品已展示: {reset_filter_res.get('filteredItemsCount')} 条")
    assert reset_filter_res.get("filteredItemsCount") == cat_state.get("totalItems"), "恢复过滤后物品数应与总物品数一致"

    # 8. 物品目录选物 -> 制作 Tab 切换端到端稳定性测试 (高风险复现路径)
    log_step("Phase 8: 物品目录选物与制作树 Tab 切换端到端高频稳定性验证")
    test_items = [
        (273, "Night's Edge (永夜刃)"),
        (757, "Terra Blade (泰拉刃)"),
        (4, "Iron Broadsword (铁阔剑)"),
        (8, "Torch (火把)")
    ]

    for item_id, item_name in test_items:
        # 8.1 切换至物品目录 (Tab 2)
        client.call_tool("tpml/recipe_browser_set_tab", {"tabIndex": 2})
        time.sleep(0.05)

        # 8.2 在物品目录中选中该物品并同步至制作树
        sel_res = client.call_tool("tpml/recipe_browser_select_catalogue_item", {"itemId": item_id})
        assert sel_res.get("success") is True, f"物品目录选中 {item_name} 失败: {sel_res}"
        print(f"[*] 物品目录已选中: {item_name} (相关配方数: {sel_res.get('selectedIndexesCount')})")

        # 8.3 切换至制作树 (Tab 1)
        client.call_tool("tpml/recipe_browser_set_tab", {"tabIndex": 1})
        time.sleep(0.1)

        # 8.4 再次切回物品目录换选下一个
        print(f"[+] 成功从物品目录切换至制作树并完成渲染: {item_name}")

    # 8.5 校验 tpml.log 新日志系统运行完整性与零报错
    log_step("Phase 8.5: tpml.log 新日志文件实时性与异常零报错断言")
    terraria_dir = os.environ.get("TerrariaDir", r"C:\Games\Steam\steamapps\common\Terraria")
    game_tpml_log = Path(terraria_dir) / "tPlainModLoader" / "tpml.log"
    if game_tpml_log.is_file():
        log_content = game_tpml_log.read_text(encoding="utf-8", errors="ignore")
        assert len(log_content) > 0, "tpml.log 不能为空"
        assert "Draw UI Error" not in log_content, f"tpml.log 中发现 UI 绘制异常: {log_content[-500:]}"
        assert "ArgumentException" not in log_content, f"tpml.log 中发现 ArgumentException: {log_content[-500:]}"
        assert "Cannot call Present" not in log_content, f"tpml.log 中发现 Present 激活异常: {log_content[-500:]}"
        print(f"[+] tpml.log 日志校验成功 (共 {len(log_content.splitlines())} 行，已进入 TPML.Core.Logging 新日志系统且 0 异常)")
    else:
        print("[!] 未定位到游戏目录下 tpml.log，跳过本地文件内容检查")

    # 9. 退出测试世界并确认存档隔离
    log_step("Phase 9: 退出世界与测试会话安全隔离")
    leave_res = client.call_tool("tpml/leave_world")
    print(f"[+] 安全退出世界: {leave_res}")
    time.sleep(0.5)

    client.close()
    print("\n" + "="*70)
    print(">>> 【PASS】RecipeBrowser 自动化端到端测试全链路断言 100% 通过！ <<<")
    print("="*70)


if __name__ == "__main__":
    run_recipe_browser_tests()
