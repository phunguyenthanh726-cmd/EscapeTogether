<#
.SYNOPSIS
    Đóng gói bản phát hành (Framework-dependent win-x64) cho Server và Client vào thư mục release/.
#>
param(
    [switch]$SelfContained,
    [switch]$NoRestore
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot

try {
    $scFlag = if ($SelfContained) { "true" } else { "false" }
    $modeLabel = if ($SelfContained) { "Self-Contained" } else { "Framework-Dependent (.NET 10 Runtime required)" }
    $serverOut = Join-Path $repoRoot "release\server"
    $clientOut = Join-Path $repoRoot "release\client"

    Write-Host "=== Publishing EscapeTogether Release [$modeLabel] ===" -ForegroundColor Cyan

    $commonArgs = @("-c", "Release")
    if ($SelfContained) {
        $commonArgs += @("-r", "win-x64", "--self-contained", "true")
    }
    if ($NoRestore) { $commonArgs += "--no-restore" }

    Write-Host "-> Publishing Server to $serverOut ..."
    & dotnet publish "src\EscapeTogether.Server\EscapeTogether.Server.csproj" @commonArgs -o $serverOut
    if ($LASTEXITCODE -ne 0) { throw "Publish Server thất bại." }

    Write-Host "-> Publishing Client to $clientOut ..."
    & dotnet publish "src\EscapeTogether.Client\EscapeTogether.Client.csproj" @commonArgs -o $clientOut
    if ($LASTEXITCODE -ne 0) { throw "Publish Client thất bại." }

    Write-Host ""
    Write-Host "=== Đóng gói hoàn tất! ===" -ForegroundColor Green
    Write-Host "  Server: $serverOut\EscapeTogether.Server.exe"
    Write-Host "  Client: $clientOut\EscapeTogether.Client.exe"
}
finally {
    Pop-Location
}
