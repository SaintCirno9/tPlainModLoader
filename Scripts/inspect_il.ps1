<#
.SYNOPSIS
    Terraria / .NET 程序集 IL 指令快速探针工具
.DESCRIPTION
    基于 Mono.Cecil 快速解析指定类型与方法的 IL 指令，支持按操作数模式、指令范围进行过滤。
    作者: SaintCirno9
.EXAMPLE
    pwsh Scripts/inspect_il.ps1 -Type "Terraria.Main" -Method "DrawInventory" -Match "talkNPC" -Context 3
    pwsh Scripts/inspect_il.ps1 -Type "Terraria.Main" -Method "DrawInventory" -Start 2165 -End 2185
#>

param (
    [Alias("Assembly", "Dll")]
    [string]$AssemblyPath = "",

    [Parameter(Position = 0, Mandatory = $true)]
    [string]$Type,

    [Parameter(Position = 1, Mandatory = $true)]
    [string]$Method,

    [Alias("Query", "Pattern", "Search")]
    [string]$Match = "",

    [int]$Start = -1,
    [int]$End = -1,
    [int]$Context = 0
)

$repoRoot = Split-Path -Parent $PSScriptRoot

# 动态解析 TerrariaDir 配置
$resolvedTerrariaDir = $env:TerrariaDir
if ([string]::IsNullOrWhiteSpace($resolvedTerrariaDir)) {
    $propsPaths = @(
        (Join-Path $repoRoot "Directory.Build.props.user"),
        (Join-Path $repoRoot "Directory.Build.props"),
        (Join-Path (Split-Path -Parent $repoRoot) "Cirno9TerrariaMods\Directory.Build.props.user")
    )
    foreach ($p in $propsPaths) {
        if (Test-Path $p) {
            $content = Get-Content $p -Raw
            if ($content -match '<TerrariaDir>(.*?)</TerrariaDir>') {
                $resolvedTerrariaDir = $matches[1].Trim()
                break
            }
        }
    }
}
if ([string]::IsNullOrWhiteSpace($resolvedTerrariaDir)) {
    $resolvedTerrariaDir = "C:\Games\Steam\steamapps\common\Terraria"
}

if ([string]::IsNullOrWhiteSpace($AssemblyPath)) {
    $AssemblyPath = Join-Path $resolvedTerrariaDir "Terraria.exe"
}

# 动态解析 Mono.Cecil.dll 路径
$cecilCandidates = @(
    (Join-Path $resolvedTerrariaDir "tPlainModLoader\Mono.Cecil.dll"),
    (Join-Path $repoRoot "packages\Mono.Cecil.0.11.5\lib\net40\Mono.Cecil.dll"),
    "C:\Games\Steam\steamapps\common\Terraria\tPlainModLoader\Mono.Cecil.dll"
)
$cecilPath = $cecilCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1

if ($null -eq $cecilPath -or -not (Test-Path $cecilPath)) {
    Write-Error "未找到 Mono.Cecil.dll。请先构建 tPlainModLoader 或确保 TerrariaDir 配置正确。"
    exit 1
}

Add-Type -Path $cecilPath
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($AssemblyPath)
$targetType = $assembly.MainModule.GetType($Type)

if ($null -eq $targetType) {
    # 模糊查找类型
    $targetType = $assembly.MainModule.Types | Where-Object { $_.Name -eq $Type -or $_.FullName -eq $Type } | Select-Object -First 1
}

if ($null -eq $targetType) {
    Write-Error "未在程序集中找到类型: $Type"
    exit 1
}

$targetMethod = $targetType.Methods | Where-Object { $_.Name -eq $Method } | Select-Object -First 1

if ($null -eq $targetMethod) {
    Write-Error "未在类型 $($targetType.FullName) 中找到方法: $Method"
    exit 1
}

if (-not $targetMethod.HasBody) {
    Write-Warning "方法 $($targetMethod.FullName) 没有方法体 (可能是 abstract 或 extern)"
    exit 0
}

$instructions = $targetMethod.Body.Instructions
$total = $instructions.Count
Write-Host "==================================================" -ForegroundColor Cyan
Write-Host "方法: $($targetType.FullName)::$($targetMethod.Name) (共 $total 条 IL 指令)" -ForegroundColor Green
Write-Host "==================================================" -ForegroundColor Cyan

if ($Start -ge 0 -or $End -ge 0) {
    $s = [Math]::Max(0, $Start)
    $e = if ($End -ge 0) { [Math]::Min($total - 1, $End) } else { $total - 1 }
    for ($i = $s; $i -le $e; $i++) {
        $ins = $instructions[$i]
        $offsetStr = "0x" + $ins.Offset.ToString("x4")
        Write-Host "[$i] ($offsetStr) $($ins.OpCode) $($ins.Operand)"
    }
    exit 0
}

if (-not [string]::IsNullOrEmpty($Match)) {
    $matchedIndices = [System.Collections.Generic.List[int]]::new()
    for ($i = 0; $i -lt $total; $i++) {
        $ins = $instructions[$i]
        $opStr = if ($ins.Operand -ne $null) { $ins.Operand.ToString() } else { "" }
        if ($ins.OpCode.Name.Contains($Match) -or $opStr.Contains($Match)) {
            $matchedIndices.Add($i)
        }
    }

    if ($matchedIndices.Count -eq 0) {
        Write-Host "未匹配到包含 '$Match' 的指令。" -ForegroundColor Yellow
        exit 0
    }

    Write-Host "找到 $($matchedIndices.Count) 处匹配:" -ForegroundColor Yellow
    $printed = [System.Collections.Generic.HashSet[int]]::new()
    foreach ($idx in $matchedIndices) {
        $from = [Math]::Max(0, $idx - $Context)
        $to = [Math]::Min($total - 1, $idx + $Context)
        for ($j = $from; $j -le $to; $j++) {
            if ($printed.Add($j)) {
                $ins = $instructions[$j]
                $offsetStr = "0x" + $ins.Offset.ToString("x4")
                if ($j -eq $idx) {
                    Write-Host " -> [$j] ($offsetStr) $($ins.OpCode) $($ins.Operand)" -ForegroundColor Magenta
                } else {
                    Write-Host "    [$j] ($offsetStr) $($ins.OpCode) $($ins.Operand)" -ForegroundColor Gray
                }
            }
        }
    }
    exit 0
}

# 默认全部输出（若指令过多给出提示）
if ($total -gt 100) {
    Write-Warning "指令总数较大 ($total)，仅展示前 50 条。建议指定 -Start/-End 或 -Match"
    $instructions | Select-Object -First 50 | ForEach-Object -Begin { $i = 0 } -Process {
        Write-Host "[$i] (0x$($_.Offset.ToString('x4'))) $($_.OpCode) $($_.Operand)"
        $i++
    }
} else {
    for ($i = 0; $i -lt $total; $i++) {
        $ins = $instructions[$i]
        Write-Host "[$i] (0x$($ins.Offset.ToString('x4'))) $($ins.OpCode) $($ins.Operand)"
    }
}
