# RadOne Publish Script
# بسته تحویل فاز ۱ — framework-dependent, win-x64
param(
    [string]$Configuration = "Release",
    [string]$OutDir = "artifacts\RadOne-1.0.0"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if (-not $root) { $root = (Get-Location).Path }
Write-Host "Root: $root"

Write-Host "==> Build ($Configuration)" -ForegroundColor Cyan
$msbuild = "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe"
& $msbuild (Join-Path $root "RadOne.sln") /t:Build /p:Configuration=$Configuration /v:m /nologo
if ($LASTEXITCODE -ne 0) { throw "Build failed" }

$publish = Join-Path $root $OutDir
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
New-Item -ItemType Directory -Force -Path $publish | Out-Null

Write-Host "==> Publish App" -ForegroundColor Cyan
& dotnet publish (Join-Path $root "src\RadOne.App\RadOne.App.csproj") `
    -c $Configuration -r win-x64 --self-contained false `
    -o $publish --no-restore 2>&1 | Write-Host

# اگر dotnet publish به خاطر NuGet CLI شکست خورد، خروجی build را کپی کن
if (-not (Test-Path (Join-Path $publish "RadOne.exe"))) {
    Write-Host "==> Fallback: copy build output" -ForegroundColor Yellow
    $src = Join-Path $root "src\RadOne.App\bin\$Configuration\net9.0-windows"
    Copy-Item "$src\*" $publish -Recurse -Force
}

Write-Host "==> Copy config + docs" -ForegroundColor Cyan
Copy-Item (Join-Path $root "config\connection.json") $publish -Force -ErrorAction SilentlyContinue
Copy-Item (Join-Path $root "docs") (Join-Path $publish "docs") -Recurse -Force -ErrorAction SilentlyContinue
Copy-Item (Join-Path $root "DESIGN.md") $publish -Force -ErrorAction SilentlyContinue

# راهنمای سریع
@"
RadOne 1.0.0 — نرم‌افزار حسابداری رادوان
=========================================
پیش‌نیاز: PostgreSQL 16+ و فایل connection.json

1. دیتابیس را بسازید (یا از DbTool استفاده کنید)
2. connection.json را تنظیم کنید
3. RadOne.exe را اجرا کنید
4. ورود: admin / RadOne@1405

اسناد: docs\ACCEPTANCE.md , docs\SCREENS.md
"@ | Set-Content (Join-Path $publish "README-FA.txt") -Encoding UTF8

Write-Host "==> Done: $publish" -ForegroundColor Green
Get-ChildItem $publish | Select-Object Name, Length | Format-Table
