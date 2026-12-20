<#
.SYNOPSIS
    EPLAN Electric P8 工业级电气图纸 AI Skill (v2.2.0) 一键自动部署与环境体检脚本。
    全面支持 EPLAN 2.7–2.9 与 2022–2027。
    默认安装到 .agents/skills；DeepSeek Harness 使用 -Target DeepSeek。首次安装专用，不覆盖旧版本。
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\deploy.ps1
    powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -Target DeepSeek -InstallVisualDeps
#>
param(
    [switch]$InstallVisualDeps,
    [switch]$SkipSmokeTest,
    [ValidateSet('Agents', 'DeepSeek')][string]$Target = 'Agents'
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

$skillName = 'eplan-electrical-schematic'
$agentsRoot = Join-Path $env:USERPROFILE ".agents"
$dshRoot = Join-Path $env:USERPROFILE ".dsh"
$legacy = Join-Path $env:USERPROFILE ".codex\skills\eplan-electrical-schematic"
$profileRoot = if ($Target -eq 'DeepSeek') { $dshRoot } else { $agentsRoot }
$parent = Join-Path $profileRoot 'skills'
$dst = Join-Path $parent $skillName
$existing = @($dst)
if ($Target -eq 'Agents') { $existing += $legacy }
foreach ($path in $existing) {
    if (Test-Path -LiteralPath $path) {
        throw "已存在技能，未覆盖：$path。请先备份并确认旧版本，再单独迁移。"
    }
}
$core = @(
    'SKILL.md',
    'scripts\preflight_check.ps1',
    'scripts\build.ps1',
    'scripts\NativeRunner.cs',
    'scripts\ProbeSymbols.cs',
    'scripts\ReflectIds.cs',
    'scripts\ReleaseVerify.cs',
    'scripts\page_manifest_gate.py',
    'scripts\pdf_object_gate.py',
    'scripts\create_pdf_viewer_copy.py',
    'scripts\visual_qa_audit.py',
    'scripts\query_eplan_docs.py',
    'scripts\make_gb_a3_frame.py',
    'references\start-here.md',
    'references\release-evidence.md',
    'references\eplan-29-compat.md',
    'references\existing-project-rework.md',
    'references\pdf-object-verification.md'
)
foreach ($file in $core) {
    if (-not (Test-Path -LiteralPath (Join-Path $skillSrc $file) -PathType Leaf)) {
        throw "安装包缺文件：$file；未安装。"
    }
}
New-Item -ItemType Directory -Force -Path $parent | Out-Null
$stage = Join-Path $profileRoot ('.eplan-stage-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
try {
    # Use a new sibling outside the skills directory; a failed copy isn't discoverable.
    $stagedSkill = Join-Path $stage $skillName
    Copy-Item -LiteralPath $skillSrc -Destination $stagedSkill -Recurse
    foreach ($file in $core) {
        $srcHash = (Get-FileHash -LiteralPath (Join-Path $skillSrc $file)).Hash
        $stagedHash = (Get-FileHash -LiteralPath (Join-Path $stagedSkill $file)).Hash
        if ($srcHash -ne $stagedHash) { throw "安装包复制校验失败：$file" }
    }
    # Move never replaces an existing directory, even if created during this run.
    [System.IO.Directory]::Move($stagedSkill, $dst)
} finally {
    if (Test-Path -LiteralPath $stage) {
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
}
Write-Host "[OK] 已复制技能文件到：$dst；尚未验证 Agent 加载。"
$installedRoot = $dst
$preflightScript = Join-Path $installedRoot "scripts\preflight_check.ps1"
$buildScript = Join-Path $installedRoot "scripts\build.ps1"

Write-Host ""
Write-Host ">>> 正在执行本机 EPLAN 环境全量体检..."
& powershell -NoProfile -ExecutionPolicy Bypass -File $preflightScript
if ($LASTEXITCODE -ne 0) { throw "文件已复制，但 EPLAN 环境体检失败（$LASTEXITCODE）。" }

if ($InstallVisualDeps) {
    $py = Get-Command python -ErrorAction SilentlyContinue
    if ($py) {
        Write-Host ""
        Write-Host ">>> 正在安装 Python 视觉与 PDF 核验依赖 (pypdfium2, pdfplumber, pillow, numpy, pypdf)..."
        & python -m pip install -q pypdfium2 pdfplumber pillow numpy pypdf
        if ($LASTEXITCODE -ne 0) { throw "文件已复制，但视觉依赖安装失败（$LASTEXITCODE）。" }
        Write-Host "[OK] Python 视觉与 PDF 核验依赖安装完成。"
    } else {
        Write-Warning "未检测到 python 命令，跳过视觉与 PDF 依赖安装。"
    }
}

if (-not $SkipSmokeTest) {
    Write-Host ""
    Write-Host ">>> 正在执行只读编译冒烟测试 (ReflectIds，不启动 EPLAN 进程、不改动任何工程)..."
    try {
        $jsonText = (& powershell -NoProfile -ExecutionPolicy Bypass -File $preflightScript -Json) -join "`n"
        $info = $jsonText | ConvertFrom-Json
        if ($null -ne $info.RecommendedPlatform -and $null -ne $info.RecommendedVariant) {
            $tmpSmoke = Join-Path $env:TEMP ("eplan_skill_smoke_" + [Guid]::NewGuid().ToString('N'))
            New-Item -ItemType Directory -Force -Path $tmpSmoke | Out-Null
            try {
                Copy-Item -Path (Join-Path $installedRoot "scripts\ReflectIds.cs") -Destination (Join-Path $tmpSmoke "ReflectIds.cs") -Force
                & powershell -NoProfile -ExecutionPolicy Bypass -File $buildScript -Module ReflectIds -SourceDir $tmpSmoke -JobArgs "PAGE_COUNTER,PAGE_NOMINATIOMN" | Select-Object -First 20
                if ($LASTEXITCODE -eq 0) {
                    Write-Host "[PASS] EPLAN 原生 API 离线编译冒烟测试通过！"
                } else {
                    Write-Warning "ReflectIds 编译测试返回非零退出码 ($LASTEXITCODE)，请检查本机 EPLAN Bin 路径或 .NET 编译器。"
                }
            } finally {
                if (Test-Path -LiteralPath $tmpSmoke) {
                    Remove-Item -LiteralPath $tmpSmoke -Recurse -Force -ErrorAction SilentlyContinue
                }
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
Write-Host "  技能文件已复制 (v2.2.0)。请启动新会话，核对加载路径并验证调用。"
Write-Host "  手动触发命令：/eplan-electrical-schematic"
Write-Host "================================================================"
