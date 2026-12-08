# Cleans (optional), restores, and builds the whole solution across every target framework.
[CmdletBinding()]
param(
    [switch]$Clean
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Push-Location $repoRoot

try {
    $dotnetToolsPath = Join-Path $HOME '.dotnet\tools'
    if (($env:PATH -split [IO.Path]::PathSeparator) -notcontains $dotnetToolsPath) {
        $env:PATH += [IO.Path]::PathSeparator + $dotnetToolsPath
    }

    $configuration = if ($env:CONFIGURATION) { $env:CONFIGURATION } else { 'Debug' }

    if ($Clean) {
        Write-Host 'Removing bin/ and obj/ under src/...'
        Get-ChildItem -Path 'src' -Directory -Recurse -Force |
            Where-Object { $_.Name -in 'bin', 'obj' } |
            Remove-Item -Recurse -Force
    }

    Write-Host 'Restoring...'
    & dotnet restore 'NetExtDumpLab.sln'
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet restore failed with exit code $LASTEXITCODE."
    }

    Write-Host "Building ($configuration)..."
    & dotnet build 'NetExtDumpLab.sln' -c $configuration --no-restore
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet build failed with exit code $LASTEXITCODE."
    }

    Write-Host 'Build complete.'
}
finally {
    Pop-Location
}