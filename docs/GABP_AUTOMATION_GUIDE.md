# GABP 游戏自动化测试与调试指南 (tPlainModLoader)

> **文档版本**：v1.0  
> **适用环境**：`tPlainModLoader` (Terraria 1.4.4+ / 1.4.5+) / `TPMLBridge`  
> **协议规范**：Game Agent Bridge Protocol v1.1 (`gabp/1`)  
> **作者**：`SaintCirno9`

---

## 1. 架构总览与价值

### 1.1 为什么需要 GABP 自动化测试？
在游戏模组（Mod）开发中，传统的手动测试或基于纯图像视觉（Computer Use）的自动化测试存在巨大痛点：
- **DirectInput 冲突**：游戏引擎的每帧轮询机制导致外部 Win32 模拟鼠标极易漏点或失效；
- **视觉往返耗时高**：通过截屏分析主菜单、选人、选图再进入世界，单次需要 8~10 轮视觉往返，耗时 30~60 秒且极易受动画干扰；
- **黑盒断言困难**：无法精确读取内部数据结构（如背包 58 格槽位、实体属性、坐标数值）。

**GABP（Game Agent Bridge Protocol）** 采用游戏内置轻量桥接模组（`TPMLBridge`），通过标准 TCP JSON-RPC 协议将游戏内部核心状态与操作直接暴露为结构化 API：

```
┌─────────────────────────┐
│ AI Agent / 自动化测试脚本│
└────────────┬────────────┘
             │ (MCP / TCP JSON-RPC，通信时延 <1ms)
             ▼
┌─────────────────────────┐
│ GABS (MCP 管理服务)     │
└────────────┬────────────┘
             │ (TCP 127.0.0.1:49153 / GABP v1.1)
             ▼
┌──────────────────────────────────────────────────────────┐
│ Terraria 进程 (tPlainModLoader)                          │
│  └─► TPMLBridge 模组                                    │
│       ├─► GABPServer (异步 TCP 监听器)                   │
│       ├─► MainThreadQueue (主渲染线程安全调度队列)        │
│       └─► TerrariaTools (原版游戏核心强类型直连 API)      │
│             ├─► WorldGen.playWorld() [1秒直入世界]        │
│             ├─► Main.playerInventory [即时开闭背包]       │
│             └─► Main.LocalPlayer.inventory [背包数据直读]│
└──────────────────────────────────────────────────────────┘
```

---

## 2. 环境配置与启动

### 2.1 GABS MCP 配置 (`~/.gabs/config.json`)
确保在 `C:\Users\<User>\.gabs\config.json` 的 `games` 字典中包含 `terraria` 节点：

```json
{
  "version": "1.0",
  "games": {
    "terraria": {
      "id": "terraria",
      "name": "Terraria (tPlainModLoader)",
      "launchMode": "DirectPath",
      "target": "C:\\Games\\Steam\\steamapps\\common\\Terraria\\tPlainModLoader\\tPlainModLoader.exe",
      "workingDir": "C:\\Games\\Steam\\steamapps\\common\\Terraria\\tPlainModLoader",
      "stopProcessName": "tPlainModLoader.exe",
      "description": "Terraria with TPMLBridge GABP Server"
    }
  }
}
```

### 2.2 模组部署与启用
`TPMLBridge` 属于 `tPlainModLoader.sln` 的标准模组工程：
1. 构建全量解决方案：
   ```bash
   dotnet build tPlainModLoader/tPlainModLoader/tPlainModLoader.sln -c Release -m /graph
   ```
2. 产物将自动部署至游戏根目录 `tPlainModLoader/Mods/TPMLBridge/`；
3. 确保 `Documents/My Games/Terraria/tPlainModLoader/enabled.json` 包含 `"SaintCirno9.TPMLBridge"`。

### 2.3 端口与鉴权机制
- **环境变量控制**（当由 GABS 启动时自动注入）：
  - `GABS_GAME_ID`：游戏标识（如 `terraria`）
  - `GABP_SERVER_PORT`：指定的监听端口
  - `GABP_TOKEN`：鉴权令牌（可选）
- **独立运行 Fallback**：若直接双击游戏启动，`TPMLBridge` 默认在 `127.0.0.1:49153` 启动监听，无 Token 限制。

---

## 3. GABP API 规范与工具列表

所有协议消息遵循 `gabp/1` 封包格式，换行符 `\n` 分隔。

### 3.1 基础握手与发现

#### `session/hello`
- **请求参数**：`{ "bridgeVersion": "1.0.0" }`
- **响应**：返回 `agentId: "terraria"`、版本号及支持的能力列表。

#### `tools/list`
- **请求参数**：`{}`
- **响应**：返回所有已注册工具的元数据（包含参数 Schema 与 Tags）。

---

### 3.2 游戏控制工具清单

| 工具名称 | Tags | 参数 | 说明 |
| :--- | :---: | :--- | :--- |
| **`tpml/get_game_state`** | `diagnostic`, `read-only` | 无 | 获取当前游戏状态（是否在菜单、世界信息、玩家血量/法力/坐标/群落等） |
| **`tpml/list_players`** | `read-only` | 无 | 获取本地及云端已保存的所有玩家角色列表（含游玩时长、难度等） |
| **`tpml/list_worlds`** | `read-only` | 无 | 获取本地及云端已保存的所有世界存档列表（含世界尺寸、模式等） |
| **`tpml/load_world`** | `lifecycle` | `playerName?`: string<br>`worldName?`: string | **一键跳过所有 UI 选人选图动画，直接载入指定角色与世界（默认优先匹配名为 `Test` 的测试角色与世界，耗时 ~1s）** |
| **`tpml/leave_world`** | `lifecycle` | 无 | 保存当前角色与世界，并退出至主菜单 |
| **`tpml/get_inventory`** | `read-only` | 无 | 获取当前玩家 58 格背包物品概览列表（ID、名称、数量、前缀等） |
| **`tpml/get_item_info`** | `read-only`, `inventory` | `slot`: integer | **读取物品栏指定槽位（0~57）物品的详细属性与完整 Tooltip 提示文本（含伤害、暴击、击退、攻速、稀有度、价格、前缀等）** |
| **`tpml/select_inventory_slot`** | `write`, `inventory` | `slot`: integer | 将指定快捷栏槽位（0~9）设为当前手持物品 |
| **`tpml/swap_inventory_slots`** | `write`, `inventory` | `fromSlot`: integer<br>`toSlot`: integer | **交换背包中两个指定槽位的物品（支持安全规整背包与快捷栏布局）** |
| **`tpml/use_held_item`** | `write`, `player`, `action` | `tileX?`: integer<br>`tileY?`: integer<br>`worldX?`: number<br>`worldY?`: number<br>`direction?`: integer<br>`altUse?`: boolean<br>`holdFrames?`: integer | **使用手持物品（支持指定目标图格/世界坐标、朝向、右键副功能以及持续按住帧数）** |
| **`tpml/give_item`** | `write`, `inventory` | `itemId`: integer<br>`stack?`: integer | 将指定物品发放到玩家背包中 |
| **`tpml/spawn_item_in_world`** | `write`, `world` | `itemId`: integer<br>`stack?`: integer | 在玩家当前位置生成地面掉落物品实体 |
| **`tpml/toggle_inventory`** | — | `open?`: boolean | 展开或折叠物品栏界面（不传参数则切换当前状态） |
| **`tpml/teleport`** | — | `tileX`: number<br>`tileY`: number | 将玩家即时传送至指定的图格世界坐标 |
| **`tpml/heal_player`** | — | 无 | 满血满蓝并清除玩家的负面 Debuff |
| **`tpml/run_command`** | — | `command`: string | 发送游戏聊天信息或执行控制台 `/` 指令 |
| **`tpml/test_instavator`** | `diagnostic`, `read-only` | 无 | 诊断 Instavator 直通车模组的注册、贴图、配方与向导联动 |
| **`tpml/get_last_build_result`** | `diagnostic`, `read-only`, `instavator` | 无 | **获取最近一次直通车建造任务的执行结果报告快照（开凿规格、深度、耗时、清理方块、放置绳索/火把/护壁统计）** |
| **`tpml/inspect_shaft`** | `diagnostic`, `read-only`, `world` | `centerX?`: integer<br>`startY?`: integer<br>`targetY?`: integer<br>`variant?`: string | **扫描矿道物理切片图格质量，量化分析直通率、绳索连续性、火把密度、液体残留与黑曜石护壁完整度** |

---

## 4. 自动化测试脚本编写范例

### 4.1 PowerShell 快速测试脚本

保存为 `test_automation.ps1`，执行 `pwsh -File test_automation.ps1` 即可实现全自动无人值守回归测试：

```powershell
# 连接 GABP Server
$client = New-Object System.Net.Sockets.TcpClient('127.0.0.1', 49153)
$stream = $client.GetStream()
$reader = New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::UTF8)
$writer = New-Object System.IO.StreamWriter($stream, [System.Text.Encoding]::UTF8)
$writer.AutoFlush = $true

function Invoke-Gabp($method, $params) {
    $req = @{
        v = 'gabp/1'
        id = [Guid]::NewGuid().ToString()
        type = 'request'
        method = $method
        params = $params
    } | ConvertTo-Json -Compress
    $writer.WriteLine($req)
    $resp = $reader.ReadLine()
    return ($resp | ConvertFrom-Json)
}

# 1. 协议握手
$hello = Invoke-Gabp 'session/hello' @{ bridgeVersion = '1.0.0' }
Write-Host "[1/5] 握手成功: $($hello.result.app.name) v$($hello.result.app.version)"

# 2. 一键秒级进图
Write-Host "[2/5] 正在直入世界..."
$load = Invoke-Gabp 'tools/call' @{ name = 'tpml/load_world'; arguments = @{} }

# 3. 轮询世界加载状态
$sw = [System.Diagnostics.Stopwatch]::StartNew()
while ($sw.ElapsedMilliseconds -lt 10000) {
    Start-Sleep -Milliseconds 300
    $state = Invoke-Gabp 'tools/call' @{ name = 'tpml/get_game_state' }
    if ($state.result.inWorld -eq $true) {
        Write-Host "[3/5] 成功进入世界! 耗时: $($sw.ElapsedMilliseconds) ms, 玩家: $($state.result.player.name)"
        break
    }
}

# 4. 操作背包与断言
$invToggle = Invoke-Gabp 'tools/call' @{ name = 'tpml/toggle_inventory'; arguments = @{ open = $true } }
Write-Host "[4/5] 打开背包状态: $($invToggle.result.inventoryOpen)"

# 5. 读取并验证背包物品
$inv = Invoke-Gabp 'tools/call' @{ name = 'tpml/get_inventory' }
Write-Host "[5/5] 成功读取背包数据，有效物品数: $($inv.result.itemCount)"
$inv.result.items | Select-Object -First 5 | ForEach-Object {
    Write-Host "  - Slot $($_.slot): [$($_.name)] x$($_.stack) (ID: $($_.id))"
}

$client.Close()
```

### 4.2 Python 异步测试客户端

```python
import json
import socket
import time

class TerrariaGABPClient:
    def __init__(self, host="127.0.0.1", port=49153):
        self.sock = socket.create_connection((host, port), timeout=5)
        self.reader = self.sock.makefile("r", encoding="utf-8")
        self.writer = self.sock.makefile("w", encoding="utf-8")

    def call(self, method: str, params: dict = None) -> dict:
        req = {
            "v": "gabp/1",
            "id": "req-1",
            "type": "request",
            "method": method,
            "params": params or {}
        }
        self.writer.write(json.dumps(req) + "\n")
        self.writer.flush()
        line = self.reader.readline()
        return json.loads(line)

    def call_tool(self, name: str, arguments: dict = None) -> dict:
        resp = self.call("tools/call", {"name": name, "arguments": arguments or {}})
        if "error" in resp and resp["error"]:
            raise RuntimeError(f"Tool error: {resp['error']}")
        return resp.get("result", {})

    def close(self):
        self.sock.close()

# 使用示例
if __name__ == "__main__":
    client = TerrariaGABPClient()
    print("握手:", client.call("session/hello"))
    print("进入世界:", client.call_tool("tpml/load_world"))
    time.sleep(1.5)
    print("游戏状态:", client.call_tool("tpml/get_game_state"))
    print("开背包:", client.call_tool("tpml/toggle_inventory", {"open": True}))
    print("背包数据:", client.call_tool("tpml/get_inventory"))
    client.close()
```

---

## 5. 扩展与自定义 API 指南

若在开发新模组时需要暴露新的自动化调试或测试接口，只需在 `tPlainModLoader/Mods/TPMLBridge/TPMLBridge/GABP/TerrariaTools.cs` 中添加两处代码：

1. **在 `GetDescriptors()` 中注册工具元数据**：
   ```csharp
   new GABPToolDescriptor
   {
       Name = "tpml/spawn_item",
       Description = "在玩家位置生成指定数量的物品。",
       InputSchema = new
       {
           type = "object",
           required = new[] { "itemId" },
           properties = new
           {
               itemId = new { type = "integer", description = "物品 ID" },
               stack = new { type = "integer", description = "生成数量，默认 1" }
           }
       }
   }
   ```

2. **在 `CallToolAsync()` 与实现方法中接入逻辑**：
   ```csharp
   case "tpml/spawn_item":
   case "tpml_spawn_item":
       {
           int id = args?["itemId"]?.Value<int>() ?? 0;
           int stack = args?["stack"]?.Value<int>() ?? 1;
           return await MainThreadQueue.EnqueueAsync(() =>
           {
               if (Main.gameMenu || Main.LocalPlayer == null)
                   return new { success = false, message = "未进入世界" };
               
               Item.NewItem(null, Main.LocalPlayer.getRect(), id, stack);
               return new { success = true, itemId = id, stack };
           });
       }
   ```
3. 重新执行 `dotnet build ...` 即可热生效。

---

## 6. 高级调试技巧：高频单步采样探针与状态防粘连

### 6.1 为什么需要高频单步采样？
当模组涉及多帧输入响应、快捷栏切换、道具消耗判定等状态机行为时，单次粗粒度的断言无法捕捉道具在“哪一帧、哪一个条件”下发生变化。通过编写高频单步采样脚本（如 `Scripts/diagnose_slot_issue.py`），可以在关键操作后以 50ms~100ms 连续采集 5~10 帧的世界与玩家状态，直观追踪状态迁移。

### 6.2 快捷栏切换与输入防粘连范式
在自动化测试中模拟切换玩家手持快捷栏槽位时，遵循以下规范：
1. **调用原版标准状态机**：
   ```csharp
   player.selectedItemState.Select(slot);
   player.selectedItemState.Update();
   ```
2. **清理上一帧输入状态**：
   ```csharp
   Main.mouseLeft = false;
   Main.mouseLeftRelease = true;
   PlayerInput.Triggers.Current.MouseLeft = false;
   player.controlUseItem = false;
   ```
   彻底杜绝由于输入粘连导致在切换槽位时触发消耗品误使用。

---

## 7. 游戏内全屏与 UI 截图 API (`tpml/capture_screenshot`)

`TPMLBridge` 提供了原生游戏截图工具，支持在任意时刻捕获游戏画面的高保真 PNG 图像：
- **工具名称**：`tpml/capture_screenshot`（GABS MCP 中映射为 `terraria_tpml_capture_screenshot`）；
- **参数**：
  - `outputPath` (string, 可选)：指定输出 PNG 的绝对路径。若不提供，默认输出至游戏根目录 `Screenshots/screenshot_<timestamp>.png`；
- **底层实现**：
  - Win32 输入线程挂接（`AttachThreadInput`）与窗口激活置顶（`SetForegroundWindow` + `HWND_TOPMOST`）；
  - 获取客户区物理矩形并执行 GDI 抓取，无论游戏是否处于后台均可保证截取到完整无遮挡的游戏画面；
- **返回结果**：`{ "success": true, "outputPath": "...", "width": 1920, "height": 1080, "fileSize": ... }`。


