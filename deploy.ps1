<#
.SYNOPSIS
    EPLAN Electric P8 工业级电气图纸 AI Skill (v2.0) 一键自动部署与环境体检脚本。
    兼容 DeepSeek Harness (.dsh/skills)、通用 Agent 规范 (.agents/skills) 及 Codex (.codex/skills)。
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\deploy.ps1
    powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -InstallVisualDeps
#>
param(
    [switch]$InstallVisualDeps,
    [switch]$SkipSmokeTest
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$pkgRoot = $PSScriptRoot
$skillSrc = Join-Path $pkgRoot "skills\eplan-electrical-schematic"
if (-not (Test-Path (Join-Path $skillSrc "SKILL.md"))) {
    $fallback = Join-Path $pkgRoot "skill\eplan-electrical-schematic"
    if (Test-Path (Join-Path $fallback "SKILL.md")) {
        $skillSrc = $fallback
    } else {
        throw "未找到源技能目录: $skillSrc"
    }
}

$targets = @(
    (Join-Path $env:USERPROFILE ".dsh\skills\eplan-electrical-schematic"),
    (Join-Path $env:USERPROFILE ".agents\skills\eplan-electrical-schematic")
)
if (Test-Path (Join-Path $env:USERPROFILE ".codex")) {
    $targets += (Join-Path $env:USERPROFILE ".codex\skills\eplan-electrical-schematic")
}

Write-Host "================================================================"
Write-Host "  EPLAN Electric P8 工业级电气图纸 AI Skill (v2.0) 自动部署"
Write-Host "================================================================"

foreach ($dst in $targets) {
    $parent = Split-Path -Parent $dst
    New-Item -ItemType Directory -Force -Path $parent | Out-Null
    if (Test-Path $dst) {
        Remove-Item -Path $dst -Recurse -Force
    }
    Copy-Item -Path $skillSrc -Destination $dst -Recurse -Force
    $skillFile = Join-Path $dst "SKILL.md"
    if (-not (Test-Path $skillFile)) {
        throw "部署校验失败，缺少: $skillFile"
    }
    Write-Host "[OK] 已安装技能到: $dst"
}

$installedRoot = $targets[0]
$preflightScript = Join-Path $installedRoot "scripts\preflight_check.ps1"
$buildScript = Join-Path $installedRoot "scripts\build.ps1"

Write-Host ""
Write-Host ">>> 正在执行本机 EPLAN 环境全量体检..."
& powershell -NoProfile -ExecutionPolicy Bypass -File $preflightScript

if ($InstallVisualDeps) {
    $py = Get-Command python -ErrorAction SilentlyContinue
    if ($py) {
        Write-Host ""
        Write-Host ">>> 正在安装 Python 视觉质检依赖 (pypdfium2, pdfplumber, pillow, numpy)..."
        & python -m pip install -q pypdfium2 pdfplumber pillow numpy
        Write-Host "[OK] Python 视觉质检依赖安装完成。"
    } else {
        Write-Warning "未检测到 python 命令，跳过视觉质检依赖安装。"
    }
}

if (-not $SkipSmokeTest) {
    Write-Host ""
    Write-Host ">>> 正在执行只读编译冒烟测试 (ReflectIds，不启动 EPLAN 进程、不改动任何工程)..."
    try {
        $jsonText = (& powershell -NoProfile -ExecutionPolicy Bypass -File $preflightScript -Json) -join "`n"
        $info = $jsonText | ConvertFrom-Json
        if ($null -ne $info.RecommendedPlatform -and $null -ne $info.RecommendedVariant) {
            $tmpSmoke = Join-Path $env:TEMP "eplan_skill_smoke_v2"
            New-Item -ItemType Directory -Force -Path $tmpSmoke | Out-Null
            Copy-Item -Path (Join-Path $installedRoot "scripts\ReflectIds.cs") -Destination (Join-Path $tmpSmoke "ReflectIds.cs") -Force
            & powershell -NoProfile -ExecutionPolicy Bypass -File $buildScript -Module ReflectIds -SourceDir $tmpSmoke -JobArgs "PAGE_COUNTER,PAGE_NOMINATIOMN" | Select-Object -First 20
            if ($LASTEXITCODE -eq 0) {
                Write-Host "[PASS] EPLAN 原生 API 离线编译冒烟测试通过！"
            } else {
                Write-Warning "ReflectIds 编译测试返回非零退出码 ($LASTEXITCODE)，请检查本机 EPLAN Bin 路径或 .NET 编译器。"
            }
        } else {
            Write-Warning "本机尚未检测到 EPLAN 安装目录，已跳过 ReflectIds 编译测试。安装 EPLAN 或设置 EPLAN_PLATFORM_BIN / EPLAN_VARIANT_BIN 后即可使用。"
        }
    } catch {
        Write-Warning ("冒烟测试跳过或出现提示: " + $_.Exception.Message)
    }
}

Write-Host ""
Write-Host "================================================================"
Write-Host "  部署完成！请重启 DeepSeek Harness / Agent 会话使新技能生效。"
Write-Host "  手动触发命令：/eplan-electrical-schematic"
Write-Host "================================================================"
