<#
.SYNOPSIS
Installs a published MurmurKey.exe to %LocalAppData%\MurmurKey\App and restarts the app.

.DESCRIPTION
Runs automatically after `dotnet publish -c Release` (see WindowsPtt.csproj). Running copies,
including a `dotnet run` development copy, are asked to exit through MurmurKey's exit signal so
an in-progress dictation finishes cleanly; copies that do not respond within the timeout are
stopped. The installed build is then started.
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$SourceExe,
    [int]$ExitTimeoutSeconds = 20
)

$ErrorActionPreference = 'Stop'
$destinationDir = Join-Path $env:LOCALAPPDATA 'MurmurKey\App'
$destination = Join-Path $destinationDir 'MurmurKey.exe'

if (-not (Test-Path -LiteralPath $SourceExe)) {
    throw "Published executable not found: $SourceExe"
}

function Get-MurmurKeyProcesses {
    @(Get-Process -Name 'MurmurKey' -ErrorAction SilentlyContinue)
}

$running = Get-MurmurKeyProcesses
if ($running.Count -gt 0) {
    Write-Output "Asking $($running.Count) running MurmurKey process(es) to exit..."
    $deadline = (Get-Date).AddSeconds($ExitTimeoutSeconds)
    while ((Get-MurmurKeyProcesses).Count -gt 0 -and (Get-Date) -lt $deadline) {
        try {
            # Auto-reset event: each Set releases one running copy.
            $signal = [System.Threading.EventWaitHandle]::OpenExisting('Local\MurmurKey.Exit')
            [void]$signal.Set()
            $signal.Dispose()
        }
        catch [System.Threading.WaitHandleCannotBeOpenedException] {
            # Builds older than the exit signal cannot be asked; stop them below.
            break
        }
        Start-Sleep -Milliseconds 500
    }

    foreach ($process in Get-MurmurKeyProcesses) {
        Write-Output "Stopping MurmurKey process $($process.Id), which did not exit in time."
        Stop-Process -Id $process.Id
        $process.WaitForExit(5000) | Out-Null
    }
}

New-Item -ItemType Directory -Path $destinationDir -ErrorAction SilentlyContinue | Out-Null
Copy-Item -LiteralPath $SourceExe -Destination $destination
Write-Output "Installed to $destination"

Start-Process -FilePath $destination -WorkingDirectory $destinationDir
Write-Output 'Started the installed MurmurKey.'
