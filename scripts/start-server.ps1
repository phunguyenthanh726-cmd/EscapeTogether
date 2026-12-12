<#
.SYNOPSIS
    Khởi chạy EscapeTogether.Server (Authoritative Raw TCP Server).
#>
param(
    [int]$Port = 5500,
    [string]$HostAddress = "0.0.0.0",
    [string]$DatabasePath = "escapetogether.db",
    [int]$DurationSeconds = 1800,
    [switch]$NoSeed
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot

try {
    $runArgs = @(
        "run", "--project", "src\EscapeTogether.Server\EscapeTogether.Server.csproj",
        "--", "--host", $HostAddress, "--port", $Port.ToString(),
        "--db", $DatabasePath, "--duration", $DurationSeconds.ToString()
    )
    if ($NoSeed) { $runArgs += "--no-seed" }

    Write-Host "=== Starting EscapeTogether.Server on ${HostAddress}:${Port} ===" -ForegroundColor Green
    & dotnet @runArgs
}
finally {
    Pop-Location
}
