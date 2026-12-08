# Runs ScenarioHost + LoadGenerator for each target framework and captures a dotnet-dump
# snapshot while the load generator's slow HTTP/WCF calls are still in flight.
[CmdletBinding()]
param(
    [string[]]$Tfms,
    [int]$HttpPort,
    [int]$HttpsPort,
    [int]$HoldSeconds,
    [int]$SettleSeconds,
    [int]$SlowCount,
    [string]$SqlConnectionString,
    [string]$OutDir
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Push-Location $repoRoot

# dotnet global tools (dotnet-dump) install here but aren't always on PATH in non-interactive shells.
$dotnetToolsPath = Join-Path $HOME '.dotnet\tools'
if (($env:PATH -split [IO.Path]::PathSeparator) -notcontains $dotnetToolsPath) {
    $env:PATH += [IO.Path]::PathSeparator + $dotnetToolsPath
}

# Optional .env at the repo root (gitignored) - see .env.example. Explicit parameters still win.
$envFile = Join-Path $repoRoot '.env'
if (Test-Path -LiteralPath $envFile) {
    foreach ($line in Get-Content -LiteralPath $envFile) {
        $entry = $line.Trim()
        if (-not $entry -or $entry.StartsWith('#')) { continue }
        if ($entry -match '^(?:export\s+)?([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(.*)$') {
            $value = $Matches[2].Trim()
            if ($value.Length -ge 2 -and (($value[0] -eq '"' -and $value[-1] -eq '"') -or ($value[0] -eq "'" -and $value[-1] -eq "'"))) {
                $value = $value.Substring(1, $value.Length - 2)
            }
            Set-Item -Path "Env:$($Matches[1])" -Value $value
        }
    }
}

function Resolve-Setting {
    param(
        [Parameter(Mandatory)][string]$ParameterName,
        [Parameter(Mandatory)][string]$EnvName,
        $Default
    )

    if ($script:BoundParameters.ContainsKey($ParameterName)) {
        return $script:BoundParameters[$ParameterName]
    }
    $envValue = [Environment]::GetEnvironmentVariable($EnvName)
    if ($null -ne $envValue -and $envValue -ne '') {
        return $envValue
    }
    return $Default
}

$script:BoundParameters = $PSBoundParameters

$tfmList = Resolve-Setting -ParameterName 'Tfms' -EnvName 'TFMS' -Default @('net6.0', 'net8.0', 'net9.0', 'net10.0')
if ($tfmList -is [string]) {
    $tfmList = $tfmList -split '[,\s]+' | Where-Object { $_ }
}
$httpPortValue = [int](Resolve-Setting -ParameterName 'HttpPort' -EnvName 'HTTP_PORT' -Default 5080)
$httpsPortValue = [int](Resolve-Setting -ParameterName 'HttpsPort' -EnvName 'HTTPS_PORT' -Default 5443)
$holdSecondsValue = [int](Resolve-Setting -ParameterName 'HoldSeconds' -EnvName 'HOLD_SECONDS' -Default 400)
$settleSecondsValue = [int](Resolve-Setting -ParameterName 'SettleSeconds' -EnvName 'SETTLE_SECONDS' -Default 5)
$slowCountValue = [int](Resolve-Setting -ParameterName 'SlowCount' -EnvName 'SLOW_COUNT' -Default 3)
$sqlConnectionStringValue = [string](Resolve-Setting -ParameterName 'SqlConnectionString' -EnvName 'SQL_CONNECTION_STRING' -Default '')
$outDirValue = [string](Resolve-Setting -ParameterName 'OutDir' -EnvName 'OUT_DIR' -Default (Join-Path $repoRoot 'dumps'))
if (-not [IO.Path]::IsPathRooted($outDirValue)) {
    $outDirValue = Join-Path $repoRoot $outDirValue
}

$readyFile = Join-Path $repoRoot 'scenario-host.ready'
$loadGeneratorReadyFile = Join-Path $repoRoot 'load-generator.ready'

# Prefer the repo-local tool manifest (.config/dotnet-tools.json) so dotnet-dump always
# matches the Microsoft-installed SDKs; fall back to a global install on PATH otherwise.
if (Test-Path -LiteralPath (Join-Path $repoRoot '.config\dotnet-tools.json')) {
    & dotnet tool restore | Out-Null
    if ($LASTEXITCODE -ne 0) {
        Pop-Location
        throw "dotnet tool restore failed with exit code $LASTEXITCODE."
    }
    $dumpExe = 'dotnet'
    $dumpPrefixArgs = @('dotnet-dump')
}
elseif (Get-Command dotnet-dump -ErrorAction SilentlyContinue) {
    $dumpExe = 'dotnet-dump'
    $dumpPrefixArgs = @()
}
else {
    Pop-Location
    throw 'dotnet-dump is required (run: dotnet tool restore, or: dotnet tool install --global dotnet-dump)'
}

$script:HostProcess = $null
$script:HostAppPid = 0

function Stop-ScenarioHost {
    # The app runs as a child of `dotnet run`, so stop it by its own pid first; killing only the
    # launcher would leave Kestrel holding the ports.
    if ($script:HostAppPid -gt 0) {
        Stop-Process -Id $script:HostAppPid -Force -ErrorAction SilentlyContinue
        $script:HostAppPid = 0
    }
    if ($script:HostProcess -and -not $script:HostProcess.HasExited) {
        if (-not $script:HostProcess.WaitForExit(10000)) {
            Stop-Process -Id $script:HostProcess.Id -Force -ErrorAction SilentlyContinue
        }
    }
    $script:HostProcess = $null
}

function Wait-ForReady {
    param([Parameter(Mandatory)][string]$HostLog)

    $timeoutSeconds = 60
    $waited = 0
    while (-not (Test-Path -LiteralPath $readyFile)) {
        if ($script:HostProcess.HasExited) {
            Write-Error "ScenarioHost exited before becoming ready; see $HostLog" -ErrorAction Continue
            return $false
        }
        if ($waited -ge $timeoutSeconds) {
            Write-Error "Timed out waiting for $readyFile" -ErrorAction Continue
            return $false
        }
        Start-Sleep -Seconds 1
        $waited++
    }
    return $true
}

function Wait-ForLoadGeneratorReady {
    param(
        [Parameter(Mandatory)][Diagnostics.Process]$Process,
        [Parameter(Mandatory)][string]$ReadyFile
    )

    $timeoutSeconds = 60
    $waited = 0
    while (-not (Test-Path -LiteralPath $ReadyFile)) {
        if ($Process.HasExited) {
            Write-Error 'LoadGenerator exited before dispatching its slow calls.' -ErrorAction Continue
            return $false
        }
        if ($waited -ge $timeoutSeconds) {
            Write-Error "Timed out waiting for $ReadyFile" -ErrorAction Continue
            return $false
        }
        Start-Sleep -Seconds 1
        $waited++
    }
    return $true
}

function Merge-HostErrorLog {
    param(
        [Parameter(Mandatory)][string]$HostLog,
        [Parameter(Mandatory)][string]$ErrorLog
    )

    if (-not (Test-Path -LiteralPath $ErrorLog)) { return }
    $errorText = Get-Content -LiteralPath $ErrorLog -Raw
    if ($errorText -and $errorText.Trim()) {
        Add-Content -LiteralPath $HostLog -Value "--- stderr ---`n$errorText"
    }
    Remove-Item -LiteralPath $ErrorLog -Force -ErrorAction SilentlyContinue
}

try {
    foreach ($tfm in $tfmList) {
        Write-Host "=== $tfm ==="
        $tfmDir = Join-Path $outDirValue $tfm
        New-Item -ItemType Directory -Path $tfmDir -Force | Out-Null
        $timestamp = [DateTime]::UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'")
        $hostLog = Join-Path $tfmDir "scenario-host.$timestamp.log"
        $hostErrorLog = "$hostLog.err"
        $dumpFile = Join-Path $tfmDir "scenario-host.$timestamp.dmp"
        $manifestFile = Join-Path $tfmDir "scenario-host.$timestamp.manifest.json"

        Remove-Item -LiteralPath $readyFile -Force -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath $loadGeneratorReadyFile -Force -ErrorAction SilentlyContinue

        $hostArgs = @(
            'run', '--project', 'src/ScenarioHost/ScenarioHost.csproj', '-f', $tfm, '--',
            '--http-port', "$httpPortValue", '--https-port', "$httpsPortValue", '--ready-file', $readyFile
        )
        if ($sqlConnectionStringValue) {
            $hostArgs += @('--sql-connection-string', $sqlConnectionStringValue)
        }

        $script:HostProcess = Start-Process -FilePath 'dotnet' -ArgumentList $hostArgs -NoNewWindow -PassThru `
            -RedirectStandardOutput $hostLog -RedirectStandardError $hostErrorLog

        if (-not (Wait-ForReady -HostLog $hostLog)) {
            Write-Error "Skipping $tfm - see $hostLog for details" -ErrorAction Continue
            Stop-ScenarioHost
            Merge-HostErrorLog -HostLog $hostLog -ErrorLog $hostErrorLog
            continue
        }

        $readyText = Get-Content -LiteralPath $readyFile -Raw
        if ($readyText -notmatch 'pid=(\d+)') {
            Write-Error "Could not read pid from $readyFile; skipping $tfm" -ErrorAction Continue
            Stop-ScenarioHost
            Merge-HostErrorLog -HostLog $hostLog -ErrorLog $hostErrorLog
            continue
        }
        $script:HostAppPid = [int]$Matches[1]
        Write-Host "ScenarioHost ($tfm) ready, pid=$($script:HostAppPid)"

        $loadGenArgs = @(
            'run', '--project', 'src/LoadGenerator/LoadGenerator.csproj', '--',
            '--http-base', "http://127.0.0.1:$httpPortValue", '--https-base', "https://127.0.0.1:$httpsPortValue",
            '--hold-seconds', "$holdSecondsValue", '--slow-count', "$slowCountValue",
            '--ready-file', $loadGeneratorReadyFile
        )
        $loadGenProcess = Start-Process -FilePath 'dotnet' -ArgumentList $loadGenArgs -NoNewWindow -PassThru

        if (-not (Wait-ForLoadGeneratorReady -Process $loadGenProcess -ReadyFile $loadGeneratorReadyFile)) {
            Stop-ScenarioHost
            Merge-HostErrorLog -HostLog $hostLog -ErrorLog $hostErrorLog
            continue
        }

        Write-Host "Slow HTTP/WCF calls dispatched; letting them settle before capturing ($settleSecondsValue s)..."
        Start-Sleep -Seconds $settleSecondsValue

        Write-Host "Collecting dump: $dumpFile"
        & $dumpExe @dumpPrefixArgs collect -p $script:HostAppPid -o $dumpFile
        if ($LASTEXITCODE -ne 0) {
            Write-Error "dotnet-dump collect failed for $tfm with exit code $LASTEXITCODE." -ErrorAction Continue
        }

        $manifest = [ordered]@{
            targetFramework = $tfm
            pid             = $script:HostAppPid
            httpPort        = $httpPortValue
            httpsPort       = $httpsPortValue
            capturedAtUtc   = $timestamp
            dumpFile        = Split-Path -Leaf $dumpFile
            hostLog         = Split-Path -Leaf $hostLog
            sqlEnabled      = [bool]$sqlConnectionStringValue
        }
        $manifest | ConvertTo-Json | Set-Content -LiteralPath $manifestFile -Encoding utf8

        $loadGenProcess.WaitForExit()

        Stop-ScenarioHost
        Merge-HostErrorLog -HostLog $hostLog -ErrorLog $hostErrorLog

        Write-Host "Done: $dumpFile"
    }

    Write-Host "All done. Dumps under $outDirValue\<tfm>\"
}
finally {
    Stop-ScenarioHost
    Remove-Item -LiteralPath $readyFile -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $loadGeneratorReadyFile -Force -ErrorAction SilentlyContinue
    Pop-Location
}
