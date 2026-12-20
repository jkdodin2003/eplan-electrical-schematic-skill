<#
.SYNOPSIS
    EPLAN Electric P8 (2.7–2.9 / 2022–2027) 全版本离线原生 API 编译运行器。
    自动探测：
      - EPLAN 2.7–2.9   (.NET Framework 4.x,   Eplan.EplApi.*u.dll)    -> 使用 64 位 csc.exe 编译并定义 EPLAN_LEGACY_2X；
      - EPLAN 2022–2026 (.NET Framework 4.8.1, Eplan.EplApi.*u.dll)    -> 使用 64 位 csc.exe 编译；
      - EPLAN 2027+     (.NET 8, Eplan.EplApi.*Netu.dll)               -> 自动生成临时 net8.0-windows 工程用 dotnet build 编译（绝不误引 native *u.dll！）。
.EXAMPLE
    .\build.ps1 -Module ReflectIds
    .\build.ps1 -Module ProbeSymbols -JobArgs "C:\Work\_probe.elk"
    .\build.ps1 -Module BuildProject -SourceDir "C:\Work" -JobArgs "C:\Work\Demo.elk" "C:\Work" "C:\Work\qa"
#>
[CmdletBinding(PositionalBinding = $false)]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [string]$Module,

    [string]$PlatformBin = "",
    [string]$VariantBin = "",
    [string]$SourceDir = "",

    [string[]]$JobArgs = @(),

    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$RemainingArgs = @()
)

$allJobArgs = @()
if ($JobArgs) { $allJobArgs += $JobArgs }
if ($RemainingArgs) { $allJobArgs += $RemainingArgs }

$ErrorActionPreference = 'Stop'
$scriptDir = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($SourceDir)) { $SourceDir = $scriptDir }

function Find-LatestEplanBin {
    param([string]$ProductFolder)
    $roots = @(
        "C:\Program Files\EPLAN\$ProductFolder",
        "D:\Program Files\EPLAN\$ProductFolder",
        "E:\Program Files\EPLAN\$ProductFolder",
        "F:\Program Files\EPLAN\$ProductFolder"
    )
    foreach ($root in $roots) {
        if (-not (Test-Path $root)) { continue }
        $bins = Get-ChildItem -Path $root -Directory -ErrorAction SilentlyContinue |
            Sort-Object Name -Descending |
            ForEach-Object { Join-Path $_.FullName "Bin" } |
            Where-Object { Test-Path $_ }
        if ($bins) { return ($bins | Select-Object -First 1) }
    }
    return ""
}

if ([string]::IsNullOrWhiteSpace($PlatformBin)) { $PlatformBin = $env:EPLAN_PLATFORM_BIN }
if ([string]::IsNullOrWhiteSpace($PlatformBin)) { $PlatformBin = Find-LatestEplanBin -ProductFolder "Platform" }
if ([string]::IsNullOrWhiteSpace($VariantBin))  { $VariantBin  = $env:EPLAN_VARIANT_BIN }
if ([string]::IsNullOrWhiteSpace($VariantBin))  { $VariantBin  = Find-LatestEplanBin -ProductFolder "Electric P8" }

if (-not (Test-Path $PlatformBin)) {
    throw "未找到 EPLAN Platform Bin 目录。请通过 -PlatformBin 或环境变量 EPLAN_PLATFORM_BIN 指定。"
}
if (-not (Test-Path $VariantBin)) {
    throw "未找到 EPLAN Electric P8 Bin 目录。请通过 -VariantBin 或环境变量 EPLAN_VARIANT_BIN 指定。"
}

$sourcePath = Join-Path $SourceDir ($Module + ".cs")
if (-not (Test-Path $sourcePath)) { $sourcePath = Join-Path $scriptDir ($Module + ".cs") }
if (-not (Test-Path $sourcePath)) { throw "未找到源模块: $Module.cs" }

$runnerPath = Join-Path $SourceDir "NativeRunner.cs"
if (-not (Test-Path $runnerPath)) { $runnerPath = Join-Path $scriptDir "NativeRunner.cs" }

$outDir = Split-Path -Parent $sourcePath
$isNet8 = @(Get-ChildItem -Path $PlatformBin -Filter "Eplan.EplApi.*Netu.dll" -ErrorAction SilentlyContinue).Count -gt 0
$verFolder = Split-Path -Leaf (Split-Path -Parent $PlatformBin)
$isLegacy2x = (-not $isNet8) -and ($verFolder -match '^(1|2)\.\d+')

$publicData = $env:EPLAN_PUBLIC_DATA
if ([string]::IsNullOrWhiteSpace($publicData)) {
    foreach ($drv in @("C:", "D:", "E:", "F:")) {
        $cand = "$drv\Users\Public\EPLAN\Data"
        if (Test-Path $cand) {
            if ($PlatformBin.StartsWith($drv, [StringComparison]::OrdinalIgnoreCase)) { $publicData = $cand; break }
            if ([string]::IsNullOrWhiteSpace($publicData)) { $publicData = $cand }
        }
    }
}
if (-not [string]::IsNullOrWhiteSpace($publicData)) { $env:EPLAN_PUBLIC_DATA = $publicData }

$runtimeLabel = if ($isNet8) { '.NET 8 (*Netu.dll, EPLAN 2027+)' } elseif ($isLegacy2x) { ".NET Framework 4.x (*u.dll, EPLAN $verFolder legacy, define EPLAN_LEGACY_2X)" } else { '.NET Framework 4.8.1 (*u.dll, EPLAN 2022-2026)' }
Write-Host "[EPLAN] PlatformBin = $PlatformBin"
Write-Host "[EPLAN] VariantBin  = $VariantBin"
Write-Host "[EPLAN] PublicData  = $publicData"
Write-Host "[EPLAN] RuntimeMode = $runtimeLabel"

$assemblies = @('Starter', 'System', 'Base', 'DataModel', 'AF', 'HEServices', 'MasterData', 'EServices', 'Gui')
$srcFiles = if ($Module -eq "ReflectIds") { @($sourcePath) } else { @($runnerPath, $sourcePath) }

$env:EPLAN_PLATFORM_BIN = $PlatformBin
$env:EPLAN_VARIANT_BIN  = $VariantBin

if (-not $isNet8) {
    # ---------------- EPLAN 2022–2026 (.NET Framework 4.8.1) ----------------
    $appPath = Join-Path $outDir ($Module + ".exe")
    $starterDll = Join-Path $PlatformBin "Eplan.EplApi.Starteru.dll"
    if (Test-Path $starterDll) {
        Copy-Item -Path $starterDll -Destination (Join-Path $outDir "Eplan.EplApi.Starteru.dll") -Force
    }
    $references = @()
    foreach ($a in $assemblies) {
        $dll = Join-Path $PlatformBin ("Eplan.EplApi." + $a + "u.dll")
        if (Test-Path $dll) { $references += "/reference:$dll" }
    }
    $csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    if (-not (Test-Path $csc)) { throw "未找到 64 位 .NET Framework 编译器: $csc" }

    $defineArgs = @()
    if ($isLegacy2x) { $defineArgs += "/define:EPLAN_LEGACY_2X" }
    & $csc /nologo /target:exe /platform:x64 /codepage:65001 $defineArgs $references "/out:$appPath" $srcFiles
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    & $appPath @allJobArgs
    exit $LASTEXITCODE
} else {
    # ---------------- EPLAN 2027+ (.NET 8, *Netu.dll) ----------------
    $dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
    if (-not $dotnet) { throw "检测到 EPLAN 2027+ (.NET 8)，但未安装 dotnet SDK，请安装 .NET 8 SDK。" }

    $tmpProjDir = Join-Path $outDir ("_net8_build_" + $Module)
    New-Item -ItemType Directory -Force -Path $tmpProjDir | Out-Null

    $refXml = ""
    foreach ($a in $assemblies) {
        $dll = Join-Path $PlatformBin ("Eplan.EplApi." + $a + "Netu.dll")
        if (-not (Test-Path $dll) -and $a -eq "Starter") {
            $dll = Join-Path $PlatformBin "Eplan.EplApi.Starteru.dll"
        }
        if (Test-Path $dll) {
            $priv = if ($a -eq "Starter") { "true" } else { "false" }
            $refXml += "    <Reference Include=`"$([IO.Path]::GetFileNameWithoutExtension($dll))`"><HintPath>$dll</HintPath><Private>$priv</Private></Reference>`n"
        }
    }
    $compileXml = ""
    foreach ($sf in $srcFiles) {
        $compileXml += "    <Compile Include=`"$sf`" />`n"
    }

    $csproj = @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net8.0-windows</TargetFramework>
    <PlatformTarget>x64</PlatformTarget>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <AssemblyName>$Module</AssemblyName>
  </PropertyGroup>
  <ItemGroup>
$compileXml  </ItemGroup>
  <ItemGroup>
$refXml  </ItemGroup>
</Project>
"@
    $csprojPath = Join-Path $tmpProjDir ($Module + ".csproj")
    [IO.File]::WriteAllText($csprojPath, $csproj, (New-Object System.Text.UTF8Encoding($false)))

    & dotnet build $csprojPath -c Release --nologo -v minimal
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    $appPath = Join-Path $tmpProjDir ("bin\Release\net8.0-windows\" + $Module + ".exe")
    & $appPath @allJobArgs
    exit $LASTEXITCODE
}
