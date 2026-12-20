<#
.SYNOPSIS
    EPLAN Electric P8 (2.7–2.9 / 2022–2027) 环境全量体检工具（只读，绝不改动任何现有工程）。
    供 DeepSeek Harness / AI Agent 在部署后或画图阶段 2 第一时间执行。
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\preflight_check.ps1
    powershell -ExecutionPolicy Bypass -File .\preflight_check.ps1 -Json
#>
param(
    [switch]$Json
)

$ErrorActionPreference = 'Continue'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

function Scan-EplanProduct {
    param([string]$FolderName)
    $found = @()
    $roots = @(
        "C:\Program Files\EPLAN\$FolderName",
        "D:\Program Files\EPLAN\$FolderName",
        "E:\Program Files\EPLAN\$FolderName",
        "F:\Program Files\EPLAN\$FolderName"
    )
    foreach ($r in $roots) {
        if (-not (Test-Path $r)) { continue }
        Get-ChildItem -Path $r -Directory -ErrorAction SilentlyContinue | Sort-Object Name -Descending | ForEach-Object {
            $bin = Join-Path $_.FullName "Bin"
            if (Test-Path $bin) {
                $isNet8 = @(Get-ChildItem -Path $bin -Filter "Eplan.EplApi.*Netu.dll" -ErrorAction SilentlyContinue).Count -gt 0
                $isLegacy = (-not $isNet8) -and ($_.Name -match '^(1|2)\.\d+')
                $found += [PSCustomObject]@{
                    Version  = $_.Name
                    Bin      = $bin
                    Runtime  = if ($isNet8) { "net8 (*Netu.dll)" } elseif ($isLegacy) { "netfx4x (*u.dll, legacy 2.x)" } else { "netfx48 (*u.dll)" }
                    IsNet8   = $isNet8
                    IsLegacy = $isLegacy
                }
            }
        }
    }
    return $found
}

$dataRoots = @()
if (-not [string]::IsNullOrWhiteSpace($env:EPLAN_PUBLIC_DATA) -and (Test-Path $env:EPLAN_PUBLIC_DATA)) { $dataRoots += $env:EPLAN_PUBLIC_DATA }
foreach ($drv in @("C:", "D:", "E:", "F:")) {
    $cand = "$drv\Users\Public\EPLAN\Data"
    if ((Test-Path $cand) -and ($dataRoots -notcontains $cand)) { $dataRoots += $cand }
}

function Find-FirstPublicFile {
    param([string[]]$SubDirs, [string]$Pattern)
    foreach ($dr in $dataRoots) {
        foreach ($sd in $SubDirs) {
            $full = Join-Path $dr $sd
            if (Test-Path $full) {
                $hit = Get-ChildItem -Path $full -Recurse -Filter $Pattern -File -ErrorAction SilentlyContinue | Select-Object -First 1
                if ($hit) { return $hit.FullName }
            }
        }
    }
    return ""
}

$platforms = @(Scan-EplanProduct -FolderName "Platform")
$variants  = @(Scan-EplanProduct -FolderName "Electric P8")

$cscPath = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$hasCsc = Test-Path $cscPath
$dotnetCmd = Get-Command dotnet -ErrorAction SilentlyContinue
$hasDotnet = $null -ne $dotnetCmd

$pyCmd = Get-Command python -ErrorAction SilentlyContinue
$pyVersion = ""
$pyPackages = [ordered]@{
    pypdfium2  = $false
    pdfplumber = $false
    PIL        = $false
    numpy      = $false
    pypdf      = $false
}
if ($pyCmd) {
    try {
        $pyVerOut = (& python --version 2>$null) -join " "
        if ($LASTEXITCODE -eq 0) {
            $pyVersion = $pyVerOut
            foreach ($pkg in @($pyPackages.Keys)) {
                & python -c "import $pkg" 2>$null
                if ($LASTEXITCODE -eq 0) { $pyPackages[$pkg] = $true }
            }
        }
    } catch { }
}

$runningEplan = @(Get-Process -Name "EPLAN","W3u" -ErrorAction SilentlyContinue | Select-Object Name, Id)

$tplZw9 = Find-FirstPublicFile -SubDirs @("模板","Templates") -Pattern "IEC_bas001.zw9"
if (-not $tplZw9) { $tplZw9 = Find-FirstPublicFile -SubDirs @("模板","Templates") -Pattern "*.zw9" }
$tplEpt = Find-FirstPublicFile -SubDirs @("模板","Templates") -Pattern "IEC_tpl003.ept"
if (-not $tplEpt) { $tplEpt = Find-FirstPublicFile -SubDirs @("模板","Templates") -Pattern "*.ept" }
$frameFn1 = Find-FirstPublicFile -SubDirs @("图框","PlotFrames") -Pattern "GB_A3_002.fn1"
if (-not $frameFn1) { $frameFn1 = Find-FirstPublicFile -SubDirs @("图框","PlotFrames") -Pattern "*.fn1" }
$contactMacro = Find-FirstPublicFile -SubDirs @("宏","Macros") -Pattern "Page_1_3_C_Triple_power_NO_SL3.ema"
$partsDb = Find-FirstPublicFile -SubDirs @("部件","Parts") -Pattern "*.alk"
if (-not $partsDb) { $partsDb = Find-FirstPublicFile -SubDirs @("部件","Parts") -Pattern "*.mdb" }

$hasLegacy2x = @($platforms | Where-Object { $_.IsLegacy }).Count -gt 0
$hasModern   = @($platforms | Where-Object { -not $_.IsLegacy }).Count -gt 0
$hasMixed2xAndModern = $hasLegacy2x -and $hasModern

$result = [PSCustomObject]@{
    Platforms           = $platforms
    Variants            = $variants
    RecommendedPlatform = if ($platforms.Count -gt 0) { $platforms[0] } else { $null }
    RecommendedVariant  = if ($variants.Count -gt 0) { $variants[0] } else { $null }
    HasLegacy2x         = $hasLegacy2x
    HasModern           = $hasModern
    HasMixed2xAndModern = $hasMixed2xAndModern
    HasCscNetFx64       = $hasCsc
    CscPath             = if ($hasCsc) { $cscPath } else { "" }
    HasDotnetCli        = $hasDotnet
    DotnetPath          = if ($hasDotnet) { $dotnetCmd.Source } else { "" }
    PythonVersion       = $pyVersion
    PythonVisualDeps    = $pyPackages
    PublicDataRoots     = $dataRoots
    TemplateZw9         = $tplZw9
    TemplateEpt         = $tplEpt
    BaseFrameFn1        = $frameFn1
    ContactMacroEma     = $contactMacro
    PartsDatabase       = $partsDb
    RunningEplanProcs   = $runningEplan
    DshSkillsDir        = Join-Path $env:USERPROFILE ".dsh\skills\eplan-electrical-schematic"
    AgentsSkillsDir     = Join-Path $env:USERPROFILE ".agents\skills\eplan-electrical-schematic"
}

if ($Json) {
    $result | ConvertTo-Json -Depth 5
    exit 0
}

Write-Host "================ EPLAN AI 环境体检报告 ================"
Write-Host ("EPLAN Platform  : " + $(if ($platforms.Count -gt 0) { ($platforms | ForEach-Object { "$($_.Version) [$($_.Runtime)] -> $($_.Bin)" }) -join " | " } else { "[未检测到！请设置环境变量 EPLAN_PLATFORM_BIN]" }))
Write-Host ("EPLAN P8 Variant: " + $(if ($variants.Count -gt 0) { ($variants | ForEach-Object { "$($_.Version) -> $($_.Bin)" }) -join " | " } else { "[未检测到！请设置环境变量 EPLAN_VARIANT_BIN]" }))
Write-Host ("C# 64位编译器   : csc.exe(NetFx48)=$hasCsc | dotnet CLI=$hasDotnet")
Write-Host ("公共数据目录    : " + $(if ($dataRoots.Count -gt 0) { $dataRoots -join " | " } else { "[未找到]" }))
Write-Host ("公共模板 .zw9   : " + $(if ($tplZw9) { $tplZw9 } else { "[未找到]" }))
Write-Host ("传统模板 .ept   : " + $(if ($tplEpt) { $tplEpt } else { "[无 / 2022+ 正常]" }))
Write-Host ("公共基图框 .fn1 : " + $(if ($frameFn1) { $frameFn1 } else { "[未找到]" }))
Write-Host ("部件库数据库    : " + $(if ($partsDb) { $partsDb } else { "[未找到]" }))
Write-Host ("接触器官方宏    : " + $(if ($contactMacro) { $contactMacro } else { "[未找到，可用 IEC_symbol/SL3 替代]" }))
Write-Host ("Python 环境     : " + $(if ($pyVersion) { $pyVersion } else { "[未安装 Python]" }))
Write-Host ("视觉质检依赖    : pypdfium2=$($pyPackages.pypdfium2) | pdfplumber=$($pyPackages.pdfplumber) | PIL=$($pyPackages.PIL) | numpy=$($pyPackages.numpy) | pypdf=$($pyPackages.pypdf)")
Write-Host ("运行中 EPLAN    : " + $(if ($runningEplan.Count -gt 0) { ($runningEplan | ForEach-Object { "$($_.Name)(PID=$($_.Id))" }) -join ", " } else { "无（离线构建安全）" }))
if ($hasMixed2xAndModern) {
    Write-Host "[WARN] 检测到同机同时安装 EPLAN 2.x 与 2022+！新版许可客户端可能覆盖 2.9 依赖的 License Client 9.1.x，导致 2.9 app.Init() 挂死或报 MAX 73.04；操作 2.9 工程前请务必先实测许可并隔离环境。" -ForegroundColor Yellow
}
Write-Host ("Skill 安装检查  : .dsh=" + (Test-Path (Join-Path $result.DshSkillsDir "SKILL.md")) + " | .agents=" + (Test-Path (Join-Path $result.AgentsSkillsDir "SKILL.md")))
Write-Host "======================================================"
