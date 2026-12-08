# 一键构建 Release 安装包：dotnet publish（自包含 win-x64）→ Inno Setup 打包。
# 用法：powershell -ExecutionPolicy Bypass -File build-installer.ps1 [-Iscc "路径\ISCC.exe"]
# 产物：installer\output\Arcaea_B50_Tool_Setup_1.0.0.exe

param(
    [string]$Iscc = ""
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path $PSScriptRoot -Parent
$csproj   = Join-Path $repoRoot "Arcaea_B50_Tool\Arcaea_B50_Tool.csproj"
$publishDir = Join-Path $repoRoot "Arcaea_B50_Tool\bin\Publish"

# 1) 发布自包含版本（目标机器无需安装 .NET 运行时）
Write-Host "==> dotnet publish (Release, win-x64, self-contained)"
dotnet publish $csproj -c Release -r win-x64 --self-contained true -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish 失败（退出码 $LASTEXITCODE）" }

# 2) 找 Inno Setup 编译器
if ($Iscc -eq "") {
    $candidates = @(
        "D:\Projects\AIGen\Turing\Tools\InnoSetup6\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    )
    $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($cmd) { $Iscc = $cmd.Source }
    foreach ($c in $candidates) {
        if ($Iscc -eq "" -and (Test-Path $c)) { $Iscc = $c }
    }
}
if ($Iscc -eq "" -or -not (Test-Path $Iscc)) {
    throw "找不到 ISCC.exe（Inno Setup 6 编译器）。可用 -Iscc 参数指定路径，或 winget install JRSoftware.InnoSetup"
}

# 3) 打包
Write-Host "==> ISCC $($Iscc)"
& $Iscc (Join-Path $PSScriptRoot "setup.iss")
if ($LASTEXITCODE -ne 0) { throw "ISCC 编译失败（退出码 $LASTEXITCODE）" }

$setup = Join-Path $PSScriptRoot "output\Arcaea_B50_Tool_Setup_1.0.0.exe"
if (Test-Path $setup) {
    $sizeMB = [math]::Round((Get-Item $setup).Length / 1MB, 1)
    Write-Host "==> 完成：$setup（$sizeMB MB）"
} else {
    throw "安装包未生成：$setup"
}