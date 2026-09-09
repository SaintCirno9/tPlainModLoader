# -*- coding: utf-8 -*-
"""
Terraria .NET Assembly Embedded Resource Extractor
Author: SaintCirno9
"""
import argparse
import os
import subprocess
import sys

import base64
import json
from pathlib import Path

PWSH_TEMPLATE = r"""
$paramsJson = [System.Text.Encoding]::UTF8.GetString([System.Convert]::FromBase64String("__PARAMS_BASE64__"))
$params = $paramsJson | ConvertFrom-Json

$ExePath = $params.ExePath
$Action = $params.Action
$TargetName = $params.TargetName
$OutputDir = $params.OutputDir
$OutputFile = $params.OutputFile

Add-Type -AssemblyName System.Reflection.Metadata

if (-not (Test-Path $ExePath)) {
    Write-Error "Assembly file not found: $ExePath"
    exit 1
}

$fs = [System.IO.File]::OpenRead($ExePath)
try {
    $pe = [System.Reflection.PortableExecutable.PEReader]::new($fs)
    if (-not $pe.HasMetadata) {
        Write-Error "File is not a managed .NET assembly: $ExePath"
        exit 1
    }
    
    $mr = [System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
    $resRva = $pe.PEHeaders.CorHeader.ResourcesDirectory.RelativeVirtualAddress
    if ($resRva -eq 0) {
        Write-Host "No embedded resources in assembly."
        exit 0
    }
    
    $resData = $pe.GetSectionData($resRva)
    
    if ($Action -eq "list") {
        Write-Host "Embedded Manifest Resources in $ExePath :"
        $index = 1
        foreach ($handle in $mr.ManifestResources) {
            $res = $mr.GetManifestResource($handle)
            $name = $mr.GetString($res.Name)
            $offset = $res.Offset
            $reader = $resData.GetReader($offset, $resData.Length - $offset)
            $len = $reader.ReadInt32()
            Write-Host ("  [{0:D2}] {1} ({2} bytes)" -f $index, $name, $len)
            $index++
        }
        exit 0
    }
    
    if ($Action -eq "extract") {
        $found = $false
        foreach ($handle in $mr.ManifestResources) {
            $res = $mr.GetManifestResource($handle)
            $name = $mr.GetString($res.Name)
            
            $match = $false
            if ($TargetName -eq "*" -or $TargetName -eq "") {
                $match = $true
            } elseif ($name -eq $TargetName -or $name.EndsWith(".$TargetName") -or $name.EndsWith($TargetName)) {
                $match = $true
            }
            
            if ($match) {
                $offset = $res.Offset
                $reader = $resData.GetReader($offset, $resData.Length - $offset)
                $len = $reader.ReadInt32()
                $bytes = $reader.ReadBytes($len)
                
                $outPath = ""
                if ($OutputFile -and ($TargetName -ne "*")) {
                    $outPath = $OutputFile
                } else {
                    $fileName = $name
                    $parts = $name.Split('.')
                    if ($parts.Length -gt 2 -and ($name.EndsWith(".dll") -or $name.EndsWith(".json") -or $name.EndsWith(".tsv"))) {
                        $fileName = $parts[-2] + "." + $parts[-1]
                    }
                    $outPath = Join-Path $OutputDir $fileName
                }
                
                $parentDir = [System.IO.Path]::GetDirectoryName($outPath)
                if ($parentDir -and -not (Test-Path $parentDir)) {
                    [System.IO.Directory]::CreateDirectory($parentDir) | Out-Null
                }
                
                [System.IO.File]::WriteAllBytes($outPath, $bytes)
                Write-Host ("[Extracted] {0} -> {1} ({2} bytes)" -f $name, $outPath, $len)
                $found = $true
                
                if ($OutputFile -and ($TargetName -ne "*")) {
                    break
                }
            }
        }
        
        if (-not $found) {
            Write-Error "Target resource '$TargetName' not found in $ExePath"
            exit 1
        }
    }
} finally {
    $fs.Close()
}
"""

def run_extractor(exe_path, action, target_name="", output_dir="", output_file=""):
    payload = json.dumps({
        "ExePath": exe_path,
        "Action": action,
        "TargetName": target_name,
        "OutputDir": output_dir,
        "OutputFile": output_file,
    })
    b64_payload = base64.b64encode(payload.encode("utf-8")).decode("ascii")
    script = PWSH_TEMPLATE.replace("__PARAMS_BASE64__", b64_payload)
    
    cmd = ["pwsh", "-NoProfile", "-Command", script]
    result = subprocess.run(
        cmd,
        capture_output=True,
        text=True,
        encoding="utf-8"
    )
    if result.stdout:
        print(result.stdout.strip())
    if result.stderr:
        print(result.stderr.strip(), file=sys.stderr)
    if result.returncode != 0:
        sys.exit(result.returncode)


def main():
    repo_root = Path(__file__).resolve().parent.parent
    props_paths = [
        repo_root / "Directory.Build.props.user",
        repo_root / "Directory.Build.props",
        repo_root.parent / "Cirno9TerrariaPlainMods" / "Directory.Build.props.user",
        repo_root.parent / "Cirno9TerrariaPlainMods" / "Directory.Build.props",
        repo_root.parent / "tPlainModLoader" / "Directory.Build.props.user",
        repo_root.parent / "tPlainModLoader" / "Directory.Build.props",
        repo_root.parent / "Cirno9TerrariaMods" / "Directory.Build.props.user",
    ]
    resolved_terraria_dir = os.environ.get("TerrariaDir")
    if not resolved_terraria_dir:
        for p in props_paths:
            if p.is_file():
                try:
                    import xml.etree.ElementTree as ET
                    tree = ET.parse(p)
                    for elem in tree.getroot().iter():
                        if elem.tag.endswith("TerrariaDir") and elem.text:
                            resolved_terraria_dir = elem.text.strip()
                            break
                except Exception:
                    pass
            if resolved_terraria_dir:
                break
    default_exe = (Path(resolved_terraria_dir) / "Terraria.exe") if resolved_terraria_dir else Path(r"C:\Games\Steam\steamapps\common\Terraria\Terraria.exe")

    parser = argparse.ArgumentParser(description="Extract embedded resources from Terraria.exe or .NET assemblies")
    parser.add_argument("exe", nargs="?", default=str(default_exe),
                        help=f"Path to Terraria.exe (defaults to {default_exe})")
    parser.add_argument("-l", "--list", action="store_true", help="List all embedded manifest resources")
    parser.add_argument("-r", "--resource", default="ReLogic.dll",
                        help="Resource name or suffix to extract (default: 'ReLogic.dll')")
    parser.add_argument("-o", "--output", help="Output file path (for single resource) or directory (with --all)")
    parser.add_argument("--all", action="store_true", help="Extract all embedded resources into output directory")
    
    args = parser.parse_args()
    exe_path = os.path.abspath(args.exe)
    
    if not os.path.exists(exe_path):
        print(f"Error: Assembly file not found at {exe_path}", file=sys.stderr)
        sys.exit(1)
        
    if args.list:
        run_extractor(exe_path, "list")
        return
        
    if args.all:
        out_dir = os.path.abspath(args.output) if args.output else os.path.join(os.path.dirname(exe_path), "extracted_resources")
        run_extractor(exe_path, "extract", target_name="*", output_dir=out_dir)
        return
        
    # Single resource extraction
    if args.output:
        out_path = os.path.abspath(args.output)
        if os.path.isdir(out_path) or out_path.endswith(os.sep):
            run_extractor(exe_path, "extract", target_name=args.resource, output_dir=out_path)
        else:
            run_extractor(exe_path, "extract", target_name=args.resource, output_file=out_path)
    else:
        # 默认提取输出到 Libs/ReLogic.dll (支持单仓与嵌套仓)
        script_dir = Path(__file__).resolve().parent
        candidates = [
            script_dir.parent / "Libs" / "ReLogic.dll",
            script_dir.parent / "Cirno9TerrariaPlainMods" / "Libs" / "ReLogic.dll",
            script_dir.parent.parent / "Cirno9TerrariaPlainMods" / "Libs" / "ReLogic.dll",
            script_dir.parent / "tPlainModLoader" / "Libs" / "ReLogic.dll",
            script_dir.parent.parent / "tPlainModLoader" / "Libs" / "ReLogic.dll",
        ]
        default_out_path = next((c for c in candidates if c.parent.is_dir()), candidates[0])
        default_out = str(default_out_path)
        run_extractor(exe_path, "extract", target_name=args.resource, output_file=default_out)

if __name__ == "__main__":
    main()
