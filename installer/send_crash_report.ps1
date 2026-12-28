<#
.SYNOPSIS
    Sends a crash/bug report for the Oakfall Armello expansion.

.DESCRIPTION
    Entirely optional and manual - run this yourself after something goes
    wrong. It does not run automatically, in the background, or on a
    schedule; nothing in this mod watches your game or phones home on its
    own. It just grabs BepInEx's log (if present) plus whatever you type,
    and sends it to the mod's authors.

.PARAMETER ArmelloPath
    Path to your Armello install. If omitted, uses the same default-detect
    logic as install.ps1.

.PARAMETER Description
    A short note about what happened. If omitted, you'll be prompted.
#>

param(
    [string]$ArmelloPath,
    [string]$Description
)

$Endpoint = "https://vibes.seanmchugh.dev/api/oakfall-crash-report"

if (-not $ArmelloPath) {
    $default = "C:\Program Files (x86)\Steam\steamapps\common\Armello"
    if (Test-Path $default) { $ArmelloPath = $default }
    else { $ArmelloPath = Read-Host "Enter your Armello install folder (the one containing armello.exe)" }
}

$logPath = Join-Path $ArmelloPath "BepInEx\LogOutput.log"
$logText = ""
if (Test-Path $logPath) {
    $logText = Get-Content $logPath -Raw
    $maxChars = 1500000  # keep comfortably under the backend's ~2MB body cap
    if ($logText.Length -gt $maxChars) {
        $logText = $logText.Substring($logText.Length - $maxChars)
        Write-Host "Log is large - sending only the most recent part."
    }
    Write-Host "Found log: $logPath ($([math]::Round($logText.Length / 1024)) KB)"
} else {
    Write-Host "No BepInEx log found at $logPath - sending your description only."
}

# The installer's own log holds the error when an install fails.
$installLog = Join-Path $ArmelloPath "Oakfall\install.log"
if (Test-Path $installLog) { $logText += "`n===== install.log =====`n" + (Get-Content $installLog -Raw); Write-Host "Found install log: $installLog" }
$logText = $logText -replace [regex]::Escape($env:USERNAME), "<user>"
if ($logText.Length -gt 1500000) { $logText = $logText.Substring($logText.Length - 1500000) }

if (-not $Description) {
    $Description = Read-Host "Briefly describe what happened (optional, press Enter to skip)"
}

$body = @{ description = $Description; log = $logText } | ConvertTo-Json -Compress

try {
    $resp = Invoke-RestMethod -Uri $Endpoint -Method Post -Body $body -ContentType "application/json; charset=utf-8"
    Write-Host "Sent. Thank you!" -ForegroundColor Green
} catch {
    $status = $_.Exception.Response.StatusCode.value__
    if ($status -eq 429) {
        Write-Host "Too many reports sent recently - please try again later, or open an issue on GitHub instead." -ForegroundColor Yellow
    } else {
        Write-Host "Failed to send: $($_.Exception.Message)" -ForegroundColor Red
        Write-Host "You can also just open an issue at the project's GitHub repo and paste this log in."
    }
}
