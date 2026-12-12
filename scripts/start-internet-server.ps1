<#
.SYNOPSIS
    Khởi chạy EscapeTogether.InternetServer (ASP.NET Core WebSocket / HTTPS Edition).
#>
param(
    [int]$Port = 8080,
    [string]$DatabasePath = "escapetogether-internet.db",
    [int]$DurationSeconds = 1800,
    [int]$GraceSeconds = 45,
    [switch]$SeedDemo
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot

try {
    $runArgs = @(
        "run", "--project", "src\EscapeTogether.InternetServer\EscapeTogether.InternetServer.csproj",
        "--", "--port", $Port.ToString(), "--db", $DatabasePath,
        "--duration", $DurationSeconds.ToString(), "--grace", $GraceSeconds.ToString()
    )
    if ($SeedDemo) { $runArgs += "--seed" }

    Write-Host "=== Starting EscapeTogether.InternetServer (WebSocket) on port $Port ===" -ForegroundColor Cyan
    & dotnet @runArgs
}
finally {
    Pop-Location
}
