<#
.SYNOPSIS
    Đóng gói đồng thời 2 phiên bản phát hành tách biệt:
      1) release/lan/      -> Bản LAN/Local gốc (Raw TCP Socket, cổng 5500)
      2) release/internet/ -> Bản Internet (ASP.NET Core WebSocket/WSS + Reconnect 45s, sẵn sàng Render/Railway/Fly.io)
#>
param(
    [switch]$SelfContained,
    [switch]$NoRestore
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot

try {
    $modeLabel = if ($SelfContained) { "Self-Contained win-x64" } else { "Framework-Dependent (.NET 10 Runtime)" }
    Write-Host "=== Publishing BOTH Editions of EscapeTogether [$modeLabel] ===" -ForegroundColor Cyan

    $commonArgs = @("-c", "Release")
    if ($SelfContained) {
        $commonArgs += @("-r", "win-x64", "--self-contained", "true")
    }
    if ($NoRestore) { $commonArgs += "--no-restore" }

    # --- EDITION 1: LAN / LOCAL (RAW TCP) ---
    $lanServerOut = Join-Path $repoRoot "release\lan\server"
    $lanClientOut = Join-Path $repoRoot "release\lan\client"

    Write-Host "[1/4] Publishing LAN Raw TCP Server -> $lanServerOut" -ForegroundColor Green
    & dotnet publish "src\EscapeTogether.Server\EscapeTogether.Server.csproj" @commonArgs -o $lanServerOut
    if ($LASTEXITCODE -ne 0) { throw "Publish LAN Server thất bại." }

    Write-Host "[2/4] Publishing LAN WPF Client     -> $lanClientOut" -ForegroundColor Green
    & dotnet publish "src\EscapeTogether.Client\EscapeTogether.Client.csproj" @commonArgs -o $lanClientOut
    if ($LASTEXITCODE -ne 0) { throw "Publish LAN Client thất bại." }

    @{
        editionKey = "lan"
        displayLabel = "LAN Raw TCP"
        defaultMode = "LanTcp"
        defaultInternetUrl = "ws://127.0.0.1:8080/ws"
    } | ConvertTo-Json | Set-Content -Path (Join-Path $lanClientOut "edition.json") -Encoding UTF8

    # --- EDITION 2: INTERNET (WEBSOCKET / HTTPS WSS) ---
    $netServerOut = Join-Path $repoRoot "release\internet\server"
    $netClientOut = Join-Path $repoRoot "release\internet\client"

    Write-Host "[3/4] Publishing Internet WSS Server -> $netServerOut" -ForegroundColor Cyan
    & dotnet publish "src\EscapeTogether.InternetServer\EscapeTogether.InternetServer.csproj" @commonArgs -o $netServerOut
    if ($LASTEXITCODE -ne 0) { throw "Publish Internet Server thất bại." }

    Write-Host "[4/4] Publishing Internet WPF Client -> $netClientOut" -ForegroundColor Cyan
    & dotnet publish "src\EscapeTogether.Client\EscapeTogether.Client.csproj" @commonArgs -o $netClientOut
    if ($LASTEXITCODE -ne 0) { throw "Publish Internet Client thất bại." }

    @{
        editionKey = "internet"
        displayLabel = "Internet WSS"
        defaultMode = "InternetWebSocket"
        defaultInternetUrl = "ws://127.0.0.1:8080/ws"
    } | ConvertTo-Json | Set-Content -Path (Join-Path $netClientOut "edition.json") -Encoding UTF8

    Write-Host ""
    Write-Host "=== Đóng gói hoàn tất cả 2 phiên bản! ===" -ForegroundColor Green
    Write-Host "  [Bản 1 - LAN Raw TCP]"
    Write-Host "    Server : $lanServerOut\EscapeTogether.Server.exe"
    Write-Host "    Client : $lanClientOut\EscapeTogether.Client.exe"
    Write-Host "  [Bản 2 - Internet WebSocket/WSS]"
    Write-Host "    Server : $netServerOut\EscapeTogether.InternetServer.exe"
    Write-Host "    Client : $netClientOut\EscapeTogether.Client.exe"
}
finally {
    Pop-Location
}
