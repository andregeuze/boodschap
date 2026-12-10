#Requires -Version 5.1
<#
.SYNOPSIS
Starts the dev website in a separate terminal and connects an Android USB device.
.EXAMPLE
.\scripts\Start-AndroidDev.ps1
.EXAMPLE
.\scripts\Start-AndroidDev.ps1 -DeviceId 'your-device-serial'
#>
[CmdletBinding()]
param(
    [string]$DeviceId,
    [string]$AdbPath,
    [ValidateRange(1, 600)]
    [int]$StartupTimeoutSeconds = 120
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($env:OS -ne 'Windows_NT') {
    throw 'This script requires Windows.'
}

$repoRoot = Split-Path -Parent $PSScriptRoot
$websiteUrl = 'http://127.0.0.1:5091'

if (-not $AdbPath) {
    $adbCommand = Get-Command adb.exe -CommandType Application -ErrorAction SilentlyContinue
    if ($adbCommand) {
        $AdbPath = $adbCommand.Source
    } else {
        $sdkRoots = @(
            $env:ANDROID_HOME
            $env:ANDROID_SDK_ROOT
            $(if ($env:LOCALAPPDATA) { Join-Path $env:LOCALAPPDATA 'Android\Sdk' })
            $(if (${env:ProgramFiles(x86)}) { Join-Path ${env:ProgramFiles(x86)} 'Android\android-sdk' })
        )
        foreach ($sdkRoot in $sdkRoots) {
            if ($sdkRoot) {
                $candidate = Join-Path $sdkRoot 'platform-tools\adb.exe'
                if (Test-Path -LiteralPath $candidate -PathType Leaf) {
                    $AdbPath = $candidate
                    break
                }
            }
        }
    }
}

if (-not $AdbPath -or -not (Test-Path -LiteralPath $AdbPath -PathType Leaf)) {
    throw 'adb.exe was not found. Install Android SDK Platform-Tools, add adb to PATH, or pass -AdbPath.'
}
$AdbPath = (Resolve-Path -LiteralPath $AdbPath).Path

$deviceOutput = @(& $AdbPath devices -l)
if ($LASTEXITCODE -ne 0) {
    throw "adb devices failed with exit code $LASTEXITCODE."
}
$usbDevices = @(
    foreach ($line in $deviceOutput) {
        if ($line -match '^(\S+)\s+device(?:\s|$)') {
            $serial = $Matches[1]
            if ($serial -notmatch '^emulator-|:|[.]_adb-tls-connect[.]_tcp[.]?$') {
                $serial
            }
        }
    }
)
if ($DeviceId) {
    if ($DeviceId -notin $usbDevices) {
        throw "USB device '$DeviceId' is not connected and authorized. Check 'adb devices -l' and accept the USB debugging prompt on the device."
    }
} elseif ($usbDevices.Count -gt 0) {
    $DeviceId = $usbDevices[0]
} else {
    throw 'No authorized USB Android device was found. Connect the device, enable USB debugging, and accept its authorization prompt.'
}
Write-Host "Using Android USB device: $DeviceId"

Add-Type -AssemblyName System.Net.Http
$httpClient = [System.Net.Http.HttpClient]::new()
$httpClient.Timeout = [TimeSpan]::FromSeconds(2)

function Test-DevWebsite {
    try {
        $response = $httpClient.GetAsync("$websiteUrl/sign-in").GetAwaiter().GetResult()
        try {
            if (-not $response.IsSuccessStatusCode) {
                Write-Verbose "Waiting for the website: HTTP $([int]$response.StatusCode)."
                return $false
            }
            $html = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
            if ($html -notmatch 'Boodschap' -or $html -notmatch '_framework/blazor.web.js') {
                throw 'Port 5091 is serving a different website. Free the port before running this script.'
            }
            return $true
        } finally {
            $response.Dispose()
        }
    } catch [System.Net.Http.HttpRequestException] {
        Write-Verbose "Waiting for the website: $($_.Exception.Message)"
        return $false
    } catch [System.Threading.Tasks.TaskCanceledException] {
        Write-Verbose 'Waiting for the website: the HTTP request timed out.'
        return $false
    }
}

try {
    $hasListener = @(
        [System.Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners() |
            Where-Object { $_.Port -eq 5091 }
    ).Count -gt 0
    $hostTerminal = $null

    if ($hasListener) {
        Write-Host "Reusing the existing website listener at $websiteUrl."
    } else {
        Get-Command dotnet.exe, npm.cmd -CommandType Application -ErrorAction Stop | Out-Null
        $shellName = if (Test-Path -LiteralPath (Join-Path $PSHOME 'pwsh.exe')) { 'pwsh.exe' } else { 'powershell.exe' }
        $escapedRoot = $repoRoot.Replace("'", "''")
        $hostCommand = @"
`$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath '$escapedRoot'
`$Host.UI.RawUI.WindowTitle = 'Boodschap Android Dev'
& npm.cmd --prefix sources\Boodschap run build:css
if (`$LASTEXITCODE -ne 0) { throw 'Tailwind build failed. Run npm --prefix sources\Boodschap ci if dependencies are missing.' }
& dotnet.exe run --project sources\Boodschap\Boodschap.csproj --launch-profile http
if (`$LASTEXITCODE -ne 0) { throw "Dev website exited with code `$LASTEXITCODE." }
"@
        $encodedCommand = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($hostCommand))
        $hostTerminal = Start-Process -FilePath (Join-Path $PSHOME $shellName) `
            -ArgumentList @('-NoProfile', '-NoExit', '-EncodedCommand', $encodedCommand) `
            -WorkingDirectory $repoRoot -PassThru
        Write-Host "Started the dev website terminal (PID $($hostTerminal.Id))."
    }

    $deadline = [DateTime]::UtcNow.AddSeconds($StartupTimeoutSeconds)
    while (-not (Test-DevWebsite)) {
        if ($hostTerminal -and $hostTerminal.HasExited) {
            throw 'The dev website terminal closed before the website became ready.'
        }
        if ([DateTime]::UtcNow -ge $deadline) {
            throw "The Boodschap website did not become ready at $websiteUrl within $StartupTimeoutSeconds seconds. Check the website terminal for build/startup errors."
        }
        Start-Sleep -Milliseconds 500
    }
} finally {
    $httpClient.Dispose()
}

& $AdbPath -s $DeviceId reverse tcp:5091 tcp:5091
if ($LASTEXITCODE -ne 0) {
    throw "Android reverse tunnel setup failed with exit code $LASTEXITCODE."
}
$tunnels = @(& $AdbPath -s $DeviceId reverse --list)
if ($LASTEXITCODE -ne 0) {
    throw "Could not verify Android reverse tunnels (exit code $LASTEXITCODE)."
}
if (-not ($tunnels | Where-Object { $_ -match '^\S+\s+tcp:5091\s+tcp:5091\s*$' })) {
    throw 'adb did not report the expected tcp:5091 -> tcp:5091 reverse tunnel.'
}

Write-Host "Dev website ready: $websiteUrl"
Write-Host "Android tunnel ready: $DeviceId tcp:5091 -> PC tcp:5091"
Write-Host 'Open the installed Boodschap Debug app. Leave the website terminal open; use Ctrl+C there to stop it.'
