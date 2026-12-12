<#
.SYNOPSIS
    Biên dịch toàn bộ giải pháp Escape Together – The Forgotten Lab.
#>
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",
    [switch]$NoRestore
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot

try {
    Write-Host "=== Building EscapeTogether ($Configuration) ===" -ForegroundColor Cyan
    $argsList = @("build", "EscapeTogether.sln", "-c", $Configuration)
    if ($NoRestore) { $argsList += "--no-restore" }

    & dotnet @argsList
    if ($LASTEXITCODE -ne 0) {
        throw "Build thất bại với mã lỗi $LASTEXITCODE."
    }

    Write-Host "=== Build hoàn tất thành công! ===" -ForegroundColor Green
}
finally {
    Pop-Location
}
