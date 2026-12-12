<#
.SYNOPSIS
    Khởi chạy một cửa sổ EscapeTogether.Client (WPF).
#>
$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot

try {
    Write-Host "=== Starting EscapeTogether.Client (WPF) ===" -ForegroundColor Cyan
    & dotnet run --project "src\EscapeTogether.Client\EscapeTogether.Client.csproj"
}
finally {
    Pop-Location
}
