<#
.SYNOPSIS
    Chạy toàn bộ bộ kiểm thử tự động xUnit của Escape Together.
#>
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",
    [string]$Filter = ""
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot

try {
    Write-Host "=== Running EscapeTogether Automated Tests ($Configuration) ===" -ForegroundColor Cyan
    $argsList = @("test", "EscapeTogether.sln", "-c", $Configuration, "--verbosity", "normal")
    if (-not [string]::IsNullOrWhiteSpace($Filter)) {
        $argsList += @("--filter", $Filter)
    }

    & dotnet @argsList
    if ($LASTEXITCODE -ne 0) {
        throw "Một số bài kiểm thử thất bại (exit code $LASTEXITCODE)."
    }

    Write-Host "=== Toàn bộ kiểm thử tự động đã PASSED! ===" -ForegroundColor Green
}
finally {
    Pop-Location
}
