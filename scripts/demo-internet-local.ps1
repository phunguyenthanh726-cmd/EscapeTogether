<#
.SYNOPSIS
    Chạy thử nhanh Phiên bản Internet cục bộ: 1 InternetServer (WebSocket :8080) + 2 Client ở chế độ Internet WSS.
#>
param(
    [int]$Port = 8080,
    [int]$GraceSeconds = 45
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot

try {
    Write-Host "=== Đóng gói / Kiểm tra bản Internet trước khi demo cục bộ ===" -ForegroundColor Cyan
    $srvExe = Join-Path $repoRoot "release\internet\server\EscapeTogether.InternetServer.exe"
    $cliExe = Join-Path $repoRoot "release\internet\client\EscapeTogether.Client.exe"

    if (-not (Test-Path $srvExe) -or -not (Test-Path $cliExe)) {
        & (Join-Path $PSScriptRoot "publish.ps1")
    }

    Write-Host "1. Đang mở InternetServer (WebSocket) trên http://127.0.0.1:$Port/ws (Seed demo bật cho thử cục bộ)..." -ForegroundColor Cyan
    Start-Process -FilePath $srvExe -ArgumentList "--port $Port --grace $GraceSeconds --seed" -WorkingDirectory (Split-Path -Parent $srvExe)

    Start-Sleep -Seconds 2

    Write-Host "2. Đang mở 2 cửa sổ Client bản Internet WSS..." -ForegroundColor Green
    Start-Process -FilePath $cliExe -WorkingDirectory (Split-Path -Parent $cliExe)
    Start-Sleep -Milliseconds 700
    Start-Process -FilePath $cliExe -WorkingDirectory (Split-Path -Parent $cliExe)

    Write-Host ""
    Write-Host "=== Đã khởi chạy Demo Bản Internet thành công! ===" -ForegroundColor Green
    Write-Host "  • Health check : http://127.0.0.1:$Port/health"
    Write-Host "  • Endpoint WS  : ws://127.0.0.1:$Port/ws"
    Write-Host "  • Demo local   : scientist_demo / operator_demo (MK: DemoLab123)"
}
finally {
    Pop-Location
}
