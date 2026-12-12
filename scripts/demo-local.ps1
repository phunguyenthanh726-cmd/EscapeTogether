<#
.SYNOPSIS
    Khởi chạy nhanh môi trường Demo cục bộ: 1 TCP Server + 2 cửa sổ WPF Client độc lập.
#>
param(
    [int]$Port = 5500,
    [int]$DurationSeconds = 1800
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot

try {
    Write-Host "=== Building EscapeTogether trước khi chạy Demo cục bộ ===" -ForegroundColor Cyan
    & dotnet build EscapeTogether.sln -c Debug
    if ($LASTEXITCODE -ne 0) {
        throw "Build thất bại."
    }

    $serverExe = Join-Path $repoRoot "src\EscapeTogether.Server\bin\Debug\net10.0\EscapeTogether.Server.exe"
    $clientExe = Join-Path $repoRoot "src\EscapeTogether.Client\bin\Debug\net10.0-windows\EscapeTogether.Client.exe"

    if (-not (Test-Path $serverExe)) { throw "Không tìm thấy $serverExe" }
    if (-not (Test-Path $clientExe)) { throw "Không tìm thấy $clientExe" }

    Write-Host "1. Đang mở EscapeTogether.Server trên cổng $Port..." -ForegroundColor Green
    Start-Process -FilePath $serverExe -ArgumentList "--port $Port --duration $DurationSeconds" -WorkingDirectory $repoRoot

    Start-Sleep -Seconds 2

    Write-Host "2. Đang mở Client 1 (Scientist - scientist_demo / DemoLab123)..." -ForegroundColor Cyan
    Start-Process -FilePath $clientExe -WorkingDirectory (Split-Path -Parent $clientExe)

    Start-Sleep -Milliseconds 700

    Write-Host "3. Đang mở Client 2 (Operator - operator_demo / DemoLab123)..." -ForegroundColor Cyan
    Start-Process -FilePath $clientExe -WorkingDirectory (Split-Path -Parent $clientExe)

    Write-Host ""
    Write-Host "=== Đã khởi chạy 1 Server + 2 Client thành công! ===" -ForegroundColor Green
    Write-Host "  • Tài khoản Demo 1: scientist_demo / DemoLab123"
    Write-Host "  • Tài khoản Demo 2: operator_demo  / DemoLab123"
}
finally {
    Pop-Location
}
