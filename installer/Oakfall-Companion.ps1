<#
.SYNOPSIS
    Oakfall companion: install wizard, and afterwards a small optional window for logs,
    on/off, sending logs to the developer, and uninstall.

.DESCRIPTION
    Nothing here is needed to PLAY Oakfall - Armello loads it on its own. This window only
    runs when you open it. Closing it never affects the game.
    Every button has a command-line twin in install.ps1 (-Disable, -Enable, -Uninstall, ...).

    Logs only leave your computer if you press "Send logs" and confirm. Nothing is sent
    automatically, ever.
#>
param(
    [string]$ArmelloPath,
    [string]$SnapshotDir,     # testing: save a PNG of each tab here and exit
    [string]$AutoAction       # testing: run Install|Disable|Enable|Uninstall as if its button was pressed, then exit
)

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[System.Windows.Forms.Application]::EnableVisualStyles()

$GitHubUrl   = "https://github.com/smchughinfo/Oakfall"
$IssuesUrl   = "$GitHubUrl/issues/new"
$ReportApi   = "https://vibes.seanmchugh.dev/api/oakfall-crash-report"
$Placeholder = "C:\Program Files (x86)\Steam\steamapps\common\Armello"
$InstallPs1  = Join-Path $PSScriptRoot "install.ps1"

Add-Type -TypeDefinition @"
using System; using System.Runtime.InteropServices;
public static class OakNative { [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, string l); }
"@

# ------------------------------------------------------------------ helpers
function Find-Armello {
    $libs = @(); $steam = $null
    foreach ($k in 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam','HKLM:\SOFTWARE\Valve\Steam','HKCU:\Software\Valve\Steam') {
        try { $p = Get-ItemProperty $k -ErrorAction Stop; $v = if ($p.InstallPath) { $p.InstallPath } else { $p.SteamPath }; if ($v) { $steam = $v; break } } catch {}
    }
    if ($steam) {
        $libs += $steam
        $vdf = Join-Path $steam "steamapps\libraryfolders.vdf"
        if (Test-Path $vdf) { foreach ($m in [regex]::Matches((Get-Content $vdf -Raw), '"path"\s+"([^"]+)"')) { $libs += ($m.Groups[1].Value -replace '\\\\','\') } }
    }
    foreach ($l in $libs) { $c = Join-Path $l "steamapps\common\Armello"; if (Test-Path (Join-Path $c "armello.exe")) { return $c } }
    return $null
}
function Test-ArmelloDir($p) { return ($p -and (Test-Path (Join-Path $p "armello.exe"))) }

# Where is Armello? param > we live inside <Armello>\Oakfall\companion > Steam auto-detect
if (-not $ArmelloPath) {
    $up = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
    if ((Split-Path $PSScriptRoot -Leaf) -eq "companion" -and (Test-ArmelloDir $up)) { $ArmelloPath = $up }
    else { $ArmelloPath = Find-Armello }
}

function Get-OakDir { Join-Path $script:Armello "Oakfall" }
function Get-State { $f = Join-Path (Get-OakDir) "state.json"; if (Test-Path $f) { try { Get-Content $f -Raw | ConvertFrom-Json } catch { $null } } else { $null } }
function Armello-Running { [bool](Get-Process -Name armello -ErrorAction SilentlyContinue) }
$script:Armello = $ArmelloPath

# ------------------------------------------------------------------ form
$form = New-Object System.Windows.Forms.Form
$form.Text = "Oakfall"
$form.Size = New-Object System.Drawing.Size(780, 680)
$form.StartPosition = "CenterScreen"
$form.Font = New-Object System.Drawing.Font("Segoe UI", 9.5)
$form.KeyPreview = $true
$ico = Join-Path $PSScriptRoot "assets\oakfall.ico"
if (Test-Path $ico) { $form.Icon = New-Object System.Drawing.Icon($ico) }

$tabs = New-Object System.Windows.Forms.TabControl
$tabs.Dock = "Fill"
$form.Controls.Add($tabs)

function New-Tab($title) { $t = New-Object System.Windows.Forms.TabPage; $t.Text = $title; $t.Padding = New-Object System.Windows.Forms.Padding(12); [void]$tabs.TabPages.Add($t); return $t }
function New-Label($text, $x, $y, $w, $h, $bold) {
    $l = New-Object System.Windows.Forms.Label; $l.Text = $text; $l.Location = New-Object System.Drawing.Point($x,$y); $l.Size = New-Object System.Drawing.Size($w,$h)
    if ($bold) { $l.Font = New-Object System.Drawing.Font("Segoe UI", 11, [System.Drawing.FontStyle]::Bold) }
    return $l
}
function New-Button($text, $x, $y, $w) {
    $b = New-Object System.Windows.Forms.Button; $b.Text = $text; $b.Location = New-Object System.Drawing.Point($x,$y); $b.Size = New-Object System.Drawing.Size($w,32); return $b
}

$tabMain = New-Tab "Oakfall"
$tabLogs = New-Tab "Logs"
$tabAbout = New-Tab "About"

# ---- Main tab
$tabMain.Controls.Add((New-Label "Oakfall - The Year the Old Oak Fell" 12 10 700 28 $true))
$tabMain.Controls.Add((New-Label "Your Armello folder (the one containing armello.exe):" 12 48 500 20 $false))
$pathBox = New-Object System.Windows.Forms.TextBox
$pathBox.Location = New-Object System.Drawing.Point(12,72); $pathBox.Size = New-Object System.Drawing.Size(560,26)
if ($script:Armello) { $pathBox.Text = $script:Armello }
$tabMain.Controls.Add($pathBox)
$browse = New-Button "Browse..." 582 70 100
$tabMain.Controls.Add($browse)
$pathHint = New-Label "Example: $Placeholder" 12 100 700 20 $false
$pathHint.ForeColor = [System.Drawing.Color]::DimGray
$tabMain.Controls.Add($pathHint)
$pathStatus = New-Label "" 12 122 740 22 $false
$tabMain.Controls.Add($pathStatus)

$stateLabel = New-Label "" 12 156 740 24 $true
$tabMain.Controls.Add($stateLabel)

$btnInstall   = New-Button "Install Oakfall" 12 190 150
$btnToggle    = New-Button "Turn Oakfall OFF" 172 190 170
$btnUninstall = New-Button "Uninstall..." 352 190 130
$btnFolder    = New-Button "Open Armello folder" 492 190 190
foreach ($b in $btnInstall,$btnToggle,$btnUninstall,$btnFolder) { $tabMain.Controls.Add($b) }

$lblAll = New-Label "" 12 232 740 18 $false
$barAll = New-Object System.Windows.Forms.ProgressBar
$barAll.Location = New-Object System.Drawing.Point(12,250); $barAll.Size = New-Object System.Drawing.Size(740,16)
$lblDetail = New-Label "" 12 270 740 18 $false
$barDetail = New-Object System.Windows.Forms.ProgressBar
$barDetail.Location = New-Object System.Drawing.Point(12,288); $barDetail.Size = New-Object System.Drawing.Size(740,16)
foreach ($c in $lblAll,$barAll,$lblDetail,$barDetail) { $c.Visible = $false; $tabMain.Controls.Add($c) }
$output = New-Object System.Windows.Forms.TextBox
$output.Multiline = $true; $output.ReadOnly = $true; $output.ScrollBars = "Vertical"
$output.Location = New-Object System.Drawing.Point(12,312); $output.Size = New-Object System.Drawing.Size(740,150)
$output.Font = New-Object System.Drawing.Font("Consolas", 9)
$tabMain.Controls.Add($output)

$note = New-Label "" 12 472 740 80 $false
$note.ForeColor = [System.Drawing.Color]::DimGray
$tabMain.Controls.Add($note)

# ---- Logs tab
$tabLogs.Controls.Add((New-Label "Live log (BepInEx\LogOutput.log). Open this window BEFORE launching Armello to see the whole log - the file is replaced each time Armello starts." 12 8 740 40 $false))
$logBox = New-Object System.Windows.Forms.TextBox
$logBox.Multiline = $true; $logBox.ReadOnly = $true; $logBox.ScrollBars = "Both"; $logBox.WordWrap = $false
$logBox.Location = New-Object System.Drawing.Point(12,50); $logBox.Size = New-Object System.Drawing.Size(740,330)
$logBox.Font = New-Object System.Drawing.Font("Consolas", 9)
$tabLogs.Controls.Add($logBox)
$tabLogs.Controls.Add((New-Label "What happened? (optional - goes with your logs if you press Send):" 12 388 500 20 $false))
$descBox = New-Object System.Windows.Forms.TextBox
$descBox.Location = New-Object System.Drawing.Point(12,410); $descBox.Size = New-Object System.Drawing.Size(740,26)
$tabLogs.Controls.Add($descBox)
$btnSend = New-Button "Send logs to the developer..." 12 446 230
$btnLogFolder = New-Button "Open log folder" 252 446 150
$tabLogs.Controls.Add($btnSend); $tabLogs.Controls.Add($btnLogFolder)
$sendNote = New-Label "Nothing is ever sent automatically. You will see exactly what goes out before anything is sent." 12 486 740 40 $false
$sendNote.ForeColor = [System.Drawing.Color]::DimGray
$tabLogs.Controls.Add($sendNote)

# ---- About tab
$about = New-Object System.Windows.Forms.TextBox
$about.Multiline = $true; $about.ReadOnly = $true; $about.BorderStyle = "None"; $about.BackColor = $tabAbout.BackColor
$about.Location = New-Object System.Drawing.Point(12,12); $about.Size = New-Object System.Drawing.Size(740,400)
$tabAbout.Controls.Add($about)
$linkGit = New-Object System.Windows.Forms.LinkLabel
$linkGit.UseMnemonic = $false; $linkGit.Text = "Project page & bug reports (GitHub)"; $linkGit.Location = New-Object System.Drawing.Point(12,420); $linkGit.Size = New-Object System.Drawing.Size(500,22)
$linkSite = New-Object System.Windows.Forms.LinkLabel
$linkSite.Text = "Browse all 45 cards: vibes.seanmchugh.dev/oakfall"; $linkSite.Location = New-Object System.Drawing.Point(12,446); $linkSite.Size = New-Object System.Drawing.Size(500,22)
$tabAbout.Controls.Add($linkGit); $tabAbout.Controls.Add($linkSite)
$linkGit.add_LinkClicked({ Start-Process $GitHubUrl })
$linkSite.add_LinkClicked({ Start-Process "https://vibes.seanmchugh.dev/oakfall" })

# ------------------------------------------------------------------ behavior
function Refresh-All {
    $script:Armello = $pathBox.Text.Trim().Trim('"').TrimEnd('\')
    $ok = Test-ArmelloDir $script:Armello
    $st = if ($ok) { Get-State } else { $null }
    if (-not $script:Armello) { $pathStatus.Text = ""; $pathStatus.ForeColor = [System.Drawing.Color]::DimGray }
    elseif ($ok) { $pathStatus.Text = "Armello found."; $pathStatus.ForeColor = [System.Drawing.Color]::SeaGreen }
    else { $pathStatus.Text = "No armello.exe in that folder - pick the folder that contains armello.exe."; $pathStatus.ForeColor = [System.Drawing.Color]::Firebrick }

    $installed = [bool]$st
    $hasPayload = (Test-Path (Join-Path $PSScriptRoot "..\payload")) -or (Test-Path (Join-Path $PSScriptRoot "payload"))
    $btnInstall.Visible = ($ok -and (-not $installed) -and $hasPayload)
    $btnToggle.Visible = $installed; $btnUninstall.Visible = $installed
    $btnFolder.Visible = $ok
    $pathBox.ReadOnly = $installed; $browse.Enabled = -not $installed
    if ($installed) {
        $btnToggle.Text = if ($st.enabled) { "Turn Oakfall OFF" } else { "Turn Oakfall ON" }
        $stateLabel.Text = if ($st.enabled) { "Oakfall is installed and ON." } else { "Oakfall is installed but OFF (your original game files are active)." }
        $stateLabel.ForeColor = if ($st.enabled) { [System.Drawing.Color]::SeaGreen } else { [System.Drawing.Color]::DarkOrange }
        $note.Text = "You don't need this window to play - launch Armello from Steam as usual. To remove everything: Uninstall here, then uninstall Armello in Steam, then delete any folder Steam leaves behind. Installed files live in $((Get-OakDir)) plus BepInEx in the game folder."
    } else {
        $stateLabel.Text = if ($ok) { "Oakfall is not installed." } else { "" }
        $stateLabel.ForeColor = [System.Drawing.Color]::DimGray
        $note.Text = "Installing backs up the game files it changes first. Windows may have warned you about this program being from an 'unknown publisher' - that's because it isn't code-signed (certificates cost money). The source is plain text you can read."
    }
    $about.Text = @"
Oakfall - The Year the Old Oak Fell

A fan-made 45-card expansion for Armello. It adds cards to your own copy of the game; it doesn't replace anything permanently - the installer keeps backups, and Turn OFF / Uninstall put your original files back.

Installed in:   $(if ($ok) { Get-OakDir } else { "(not installed)" })
Armello folder: $($script:Armello)
Plugin log:     $(Join-Path $script:Armello 'BepInEx\LogOutput.log')

This companion is OPTIONAL. Oakfall works whenever you launch Armello from Steam; this window only runs when you open it, and closing it never affects the game.

First launch: expect it to be slow once (about a minute). BepInEx downloads a few Unity files (internet needed) and builds its working files; it only happens again if Armello or BepInEx is updated. The game does not restart itself during this.

Some cards use a small plugin (BepInEx + Harmony). If a card misbehaves, the Logs tab shows what the plugin is doing.

Found a bug? Please open an issue on GitHub. If you sent your logs from the Logs tab, include the report ID it gave you so the right logs can be matched.

Console window: Oakfall hides BepInEx's console window if it installed BepInEx itself. To bring it back: BepInEx\config\BepInEx.cfg, [Logging.Console] Enabled = true.
"@
    $about.Text = ($about.Text -replace "`r?`n","`r`n")
    $about.SelectionStart = 0; $about.SelectionLength = 0
}

function Run-Installer([string[]]$extra, [string]$title) {
    if (Armello-Running) { [void][System.Windows.Forms.MessageBox]::Show("Armello is running. Close it first.", "Oakfall"); return $false }
    $out = Join-Path $env:TEMP "oakfall_gui_out.txt"; $err = Join-Path $env:TEMP "oakfall_gui_err.txt"
    Remove-Item $out,$err -ErrorAction SilentlyContinue
    $output.Text = "$title`r`n"
    $argl = @("-NoProfile","-ExecutionPolicy","Bypass","-File","`"$InstallPs1`"","-ArmelloPath","`"$($script:Armello)`"","-Yes")
    foreach ($e in @($extra)) { if ($e) { $argl += $e } }
    $p = Start-Process powershell.exe -ArgumentList $argl -WindowStyle Hidden -PassThru -RedirectStandardOutput $out -RedirectStandardError $err
    $null = $p.Handle   # keeps ExitCode readable after exit
    foreach ($b in $btnInstall,$btnToggle,$btnUninstall) { $b.Enabled = $false }
    $pos = 0
    while (-not $p.HasExited) {
        Start-Sleep -Milliseconds 400; [System.Windows.Forms.Application]::DoEvents()
        if (Test-Path $out) {
            try {
                $fs = [System.IO.File]::Open($out,'Open','Read','ReadWrite'); $sr = New-Object System.IO.StreamReader($fs)
                $all = $sr.ReadToEnd(); $sr.Close()
                if ($all.Length -gt $pos) { $output.AppendText(($all.Substring($pos) -replace "`r?`n","`r`n")); $pos = $all.Length }
                $steps = [regex]::Matches($all, '==> \[(\d+)/(\d+)\] ([^\r\n]+)')
                if ($steps.Count -gt 0) {
                    $last = $steps[$steps.Count - 1]
                    $barAll.Maximum = [int]$last.Groups[2].Value; $barAll.Value = [math]::Min([int]$last.Groups[1].Value, $barAll.Maximum)
                    $lblAll.Text = "Overall: step $($last.Groups[1].Value) of $($last.Groups[2].Value) - $($last.Groups[3].Value)"
                    $lblAll.Visible = $true; $barAll.Visible = $true
                    $art = [regex]::Matches($all, '\[art (\d+)/(\d+)\] (\w+)')
                    if ($last.Groups[3].Value -like "Building animated art*" -and $art.Count -gt 0) {
                        $a = $art[$art.Count - 1]
                        $barDetail.Maximum = [int]$a.Groups[2].Value; $barDetail.Value = [int]$a.Groups[1].Value
                        $lblDetail.Text = "Card $($a.Groups[1].Value) of $($a.Groups[2].Value) done (last: $($a.Groups[3].Value))"
                        $lblDetail.Visible = $true; $barDetail.Visible = $true
                    } else { $lblDetail.Visible = $false; $barDetail.Visible = $false }
                }
            } catch {}
        }
    }
    $p.WaitForExit()
    $all = if (Test-Path $out) { Get-Content $out -Raw } else { "" }
    if ($all -and $all.Length -gt $pos) { $output.AppendText(($all.Substring($pos) -replace "`r?`n","`r`n")) }
    if ((Test-Path $err) -and (Get-Item $err).Length -gt 0) { $output.AppendText("`r`n" + (Get-Content $err -Raw)) }
    foreach ($b in $btnInstall,$btnToggle,$btnUninstall) { $b.Enabled = $true }
    foreach ($c in $lblAll,$barAll,$lblDetail,$barDetail) { $c.Visible = $false }
    $code = $p.ExitCode
    Refresh-All | Out-Null
    return [bool]($code -eq 0)
}

$browse.add_Click({
    $d = New-Object System.Windows.Forms.FolderBrowserDialog
    $d.Description = "Choose your Armello folder (the one containing armello.exe), e.g. $Placeholder"
    if ($pathBox.Text -and (Test-Path $pathBox.Text)) { $d.SelectedPath = $pathBox.Text }
    if ($d.ShowDialog() -eq "OK") { $pathBox.Text = $d.SelectedPath }
})
$pathBox.add_TextChanged({ Refresh-All })
$btnFolder.add_Click({ Start-Process explorer.exe $script:Armello })
$btnInstall.add_Click({
    $ok = Run-Installer @() "Installing Oakfall (usually a minute or a few - this window stays responsive)..."
    if ($ok) { [void][System.Windows.Forms.MessageBox]::Show("Oakfall is installed.`n`nLaunch Armello from Steam as usual.`n`nHeads up: the FIRST launch takes noticeably longer (about a minute on our test PC). BepInEx downloads a few Unity files (so you need to be online) and builds its working files once. Just let it reach the menu - the game does not restart itself. Every launch after that is normal.`n`nWe put an 'Oakfall' link on your desktop. It's optional - come back to it any time to see logs, turn Oakfall on/off, send logs, or uninstall.", "Oakfall") }
    else { [void][System.Windows.Forms.MessageBox]::Show("The install didn't finish. Your game files were not changed unless the log above says otherwise.`n`nOn the Logs tab you can send the logs to the developer, and then open a GitHub issue with the report ID.", "Oakfall"); $tabs.SelectedTab = $tabLogs }
})
$btnToggle.add_Click({
    $st = Get-State
    $warn = "Make sure Armello is NOT running. Changing game files while it runs could make the game unstable."
    if ($st.enabled) {
        $go = [System.Windows.Forms.MessageBox]::Show("Turn Oakfall OFF?`n`n$warn`n`nYour original game files are put back (instant, nothing is deleted). Saved games that contain Oakfall cards may not load until you turn it back ON.`n`nIs Armello closed, and do you want to continue?", "Oakfall", "YesNo", "Warning")
        if ($go -eq "Yes") { [void](Run-Installer @("-Disable") "Turning Oakfall OFF...") }
    } else {
        $go = [System.Windows.Forms.MessageBox]::Show("Turn Oakfall ON?`n`n$warn`n`nIs Armello closed, and do you want to continue?", "Oakfall", "YesNo", "Warning")
        if ($go -eq "Yes") { [void](Run-Installer @("-Enable") "Turning Oakfall ON...") }
    }
})
$btnUninstall.add_Click({
    $go = [System.Windows.Forms.MessageBox]::Show("Uninstall Oakfall?`n`nThis puts your original game files back and removes everything Oakfall added (cards, art, plugin, and BepInEx if Oakfall installed it).`n`nTip: afterwards, if you also want Armello itself gone, uninstall it in Steam and delete any folder Steam leaves behind.", "Oakfall", "YesNo", "Warning")
    if ($go -eq "Yes") {
        $ok = Run-Installer @("-Uninstall") "Uninstalling Oakfall..."
        if ($ok) { [void][System.Windows.Forms.MessageBox]::Show("Oakfall is removed. This window will close.", "Oakfall"); $form.Close() }
    }
})

# ---- log tailing
$script:logPos = 0; $script:logPath = $null
$logTimer = New-Object System.Windows.Forms.Timer; $logTimer.Interval = 1000
$logTimer.add_Tick({
    $p = Join-Path $script:Armello "BepInEx\LogOutput.log"
    if (-not (Test-Path $p)) { if ($logBox.Text -eq "") { $logBox.Text = "(No log yet - it appears when Armello starts with Oakfall installed.)" }; return }
    try {
        $fs = [System.IO.File]::Open($p,'Open','Read','ReadWrite,Delete')
        try {
            if ($fs.Length -lt $script:logPos -or $script:logPath -ne $p) { $script:logPos = 0; $logBox.Clear(); $script:logPath = $p }
            if ($fs.Length -gt $script:logPos) {
                [void]$fs.Seek($script:logPos,'Begin')
                $sr = New-Object System.IO.StreamReader($fs, [System.Text.Encoding]::UTF8)
                $chunk = $sr.ReadToEnd(); $script:logPos = $fs.Position
                $logBox.AppendText(($chunk -replace "`r?`n","`r`n"))
            }
        } finally { $fs.Close() }
    } catch {}
})
$logTimer.Start()
$btnLogFolder.add_Click({ $d = Join-Path $script:Armello "BepInEx"; if (Test-Path $d) { Start-Process explorer.exe $d } })

# ---- send logs
$btnSend.add_Click({
    $logFile = Join-Path $script:Armello "BepInEx\LogOutput.log"
    $instFile = Join-Path (Get-OakDir) "install.log"
    $files = @(); foreach ($f in $logFile,$instFile) { if (Test-Path $f) { $files += $f } }
    if ($files.Count -eq 0 -and -not $descBox.Text.Trim()) { [void][System.Windows.Forms.MessageBox]::Show("There are no logs yet, and no note to send.", "Oakfall"); return }
    $list = ($files | ForEach-Object { " - $_  ($([math]::Round((Get-Item $_).Length/1KB)) KB)" }) -join "`n"
    if (-not $list) { $list = " - (no log files found)" }
    $msg = "This will EMAIL the following to the Oakfall developer (Sean), through vibes.seanmchugh.dev:`n`n$list`n - your note above (optional): " + $(if ($descBox.Text.Trim()) { "yes" } else { "none" }) + "`n`nBefore sending, your Windows user name is replaced with <user> in file paths. Nothing else on your computer is read or sent - these are the only files.`n`nYou'll get a report ID to quote in a GitHub issue.`n`nSend?"
    if ([System.Windows.Forms.MessageBox]::Show($msg, "Send logs?", "YesNo", "Question") -ne "Yes") { return }

    $text = ""
    foreach ($f in $files) { $raw = [System.IO.File]::Open($f,'Open','Read','ReadWrite,Delete'); $sr = New-Object System.IO.StreamReader($raw); $c = $sr.ReadToEnd(); $sr.Close(); $text += "===== $f =====`n$c`n" }
    $text = $text -replace [regex]::Escape($env:USERNAME), "<user>"
    if ($text.Length -gt 1500000) { $text = $text.Substring($text.Length - 1500000) }
    $sha = [System.Security.Cryptography.SHA256]::Create()
    $bytes = $sha.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($text + [guid]::NewGuid().ToString() + (Get-Date).Ticks))
    $id = "OAK-" + (($bytes[0..4] | ForEach-Object { $_.ToString("X2") }) -join "").Substring(0,8)
    $body = @{ description = $descBox.Text.Trim(); log = $text; reportId = $id } | ConvertTo-Json -Compress
    try {
        [void](Invoke-RestMethod -Uri $ReportApi -Method Post -Body ([System.Text.Encoding]::UTF8.GetBytes($body)) -ContentType "application/json; charset=utf-8")
        [System.Windows.Forms.Clipboard]::SetText($id)
        $go = [System.Windows.Forms.MessageBox]::Show("Sent. Thank you!`n`nYour report ID is:`n`n    $id`n`n(copied to your clipboard)`n`nPlease open an issue on GitHub and include this ID, plus what you were doing. Open GitHub now?", "Logs sent", "YesNo", "Information")
        if ($go -eq "Yes") { Start-Process $IssuesUrl }
    } catch {
        $code = try { [int]$_.Exception.Response.StatusCode } catch { 0 }
        $why = if ($code -eq 429) { "Too many reports have been sent recently. Please try again later." } else { $_.Exception.Message }
        [void][System.Windows.Forms.MessageBox]::Show("Couldn't send: $why`n`nYou can still open a GitHub issue and paste the log from $logFile.", "Oakfall")
    }
})

$form.add_Shown({
    [void][OakNative]::SendMessage($pathBox.Handle, 0x1501, [IntPtr]1, $Placeholder)   # grey placeholder text
    Refresh-All
    if ($AutoAction) {
        $x = @(switch ($AutoAction) { "Install" { @() } "Disable" { @("-Disable") } "Enable" { @("-Enable") } "Uninstall" { @("-Uninstall") } })
        $ok = Run-Installer $x "AutoAction $AutoAction"
        Set-Content (Join-Path $env:TEMP "oakfall_gui_autoaction.txt") ("exit_ok=$ok`r`n" + $output.Text)
        $form.Close()
    }
    if ($SnapshotDir) {
        New-Item -ItemType Directory -Path $SnapshotDir -Force | Out-Null
        $logTimer.Stop(); $logTimer.Interval = 1; $logTimer.Start(); Start-Sleep -Milliseconds 1500; [System.Windows.Forms.Application]::DoEvents()
        $i = 0
        foreach ($t in $tabs.TabPages) {
            $tabs.SelectedTab = $t; [System.Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 300; [System.Windows.Forms.Application]::DoEvents()
            $bmp = New-Object System.Drawing.Bitmap($form.Width, $form.Height)
            $form.DrawToBitmap($bmp, (New-Object System.Drawing.Rectangle(0,0,$form.Width,$form.Height)))
            $bmp.Save((Join-Path $SnapshotDir ("tab{0}.png" -f $i)), [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose(); $i++
        }
        $form.Close()
    }
})
$form.add_FormClosed({ $logTimer.Stop() })

[void]$form.ShowDialog()
