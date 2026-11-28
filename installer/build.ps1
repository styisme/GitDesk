# GitDesk 安装包一键构建脚本
# 用法：powershell -ExecutionPolicy Bypass -File installer\build.ps1 [-Version <版本>] [-SkipPublish] [-InnoCompiler <ISCC.exe>]
# 产物：dist\GitDesk-<版本>-x64-setup.exe

param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$Version = "",
    [string]$InnoCompiler = "",
    [switch]$SkipPublish
)

$ErrorActionPreference = "Stop"
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent $scriptDir
$project = Join-Path $repoRoot "src\GitDesk.Windows\GitDesk.Windows.csproj"
$publishDir = Join-Path $repoRoot "publish"
$distDir = Join-Path $repoRoot "dist"
$issFile = Join-Path $scriptDir "GitDesk.iss"

$dotnet = "C:\dotnet\dotnet.exe"
if (-not (Test-Path $dotnet)) { $dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source }
if (-not $dotnet) { throw "找不到 dotnet，请先安装 .NET 10 SDK" }

if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = ([regex]::Match((Get-Content $project -Raw), '<Version>([^<]+)</Version>')).Groups[1].Value
}
if (-not $Version) { throw "无法确定版本号：请在 csproj 写 <Version>，或用 -Version 传入" }

if (-not $SkipPublish) {
    Write-Host "[1/3] 发布 GitDesk ($Version, $Runtime, self-contained)…" -ForegroundColor Cyan
    if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
    & $dotnet publish $project -c $Configuration -r $Runtime --self-contained true `
        -p:Version=$Version -p:DebugType=None -p:DebugSymbols=false -o $publishDir
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish 失败" }
} else {
    Write-Host "[1/3] 跳过发布，使用已有 publish 目录" -ForegroundColor Yellow
    if (-not (Test-Path (Join-Path $publishDir "GitDesk.Windows.exe"))) {
        throw "publish 目录不存在或缺少 GitDesk.Windows.exe"
    }
}

Write-Host "[2/3] 查找 Inno Setup 编译器…" -ForegroundColor Cyan
if ([string]::IsNullOrWhiteSpace($InnoCompiler)) {
    $candidates = @(
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"),
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe"
    )
    $command = Get-Command iscc -ErrorAction SilentlyContinue
    if ($command) { $candidates += $command.Source }
    $InnoCompiler = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $InnoCompiler -or -not (Test-Path $InnoCompiler)) {
    throw "未找到 ISCC.exe。请安装 Inno Setup 6：winget install --id JRSoftware.InnoSetup -e"
}

Write-Host "[3/3] 编译安装包…" -ForegroundColor Cyan
New-Item -ItemType Directory -Force -Path $distDir | Out-Null
& $InnoCompiler "/DMyAppVersion=$Version" $issFile
if ($LASTEXITCODE -ne 0) { throw "ISCC 编译失败" }

$setup = Get-ChildItem $distDir -Filter "*-x64-setup.exe" |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not $setup) { throw "安装包未生成" }
Write-Host "完成：$($setup.FullName)" -ForegroundColor Green
Write-Host "大小：$([math]::Round($setup.Length / 1MB, 1)) MB"
