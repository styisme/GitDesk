# 构建 + 自测一键脚本
# 用法：powershell -ExecutionPolicy Bypass -File build.ps1 [-Repo <外部仓库路径>]

param(
    [string]$Repo = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

Write-Host "[1/3] 还原并编译…" -ForegroundColor Cyan
dotnet build (Join-Path $root "GitDesk.slnx") -v m
if ($LASTEXITCODE -ne 0) { throw "编译失败" }

Write-Host "[2/3] 服务层自测…" -ForegroundColor Cyan
$exe = Join-Path $root "src\GitDesk.Windows\bin\Debug\net10.0-windows\GitDesk.Windows.exe"
$out = Join-Path $root "selftest.txt"
if (Test-Path $out) { Remove-Item $out }

$arguments = @("--selftest")
if ([string]::IsNullOrWhiteSpace($Repo)) { $arguments += "" } else { $arguments += $Repo }
$arguments += $out

Start-Process -FilePath $exe -ArgumentList $arguments -Wait -NoNewWindow
Get-Content $out

Write-Host "[3/3] 启动应用" -ForegroundColor Cyan
Start-Process -FilePath $exe
