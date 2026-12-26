#!/usr/bin/env python3
"""On-screen status text: what the automation is doing right now.

Shows whatever the rig last published with desktop_automation.set_status()
("Clicking Singleplayer...", "Waiting for the main menu...") in a banner at the
top of the game screen, so a person watching can see each step and exactly where
a run stopped.

It is a small hidden PowerShell window that stays on top of the game. It closes
itself when Armello closes (config: status_overlay.close_when_game_closes), and
the rig closes it when a match is ready.

  python3 status_overlay.py start     show it
  python3 status_overlay.py stop      hide it

From code:
  with status_display():  # keeps it open across several steps, closes at the end
      ...
"""
import sys
from contextlib import contextmanager

import overlay_util
from rig_config import cfg

NAME = "status_overlay"


def _script(screen, x, y, width, height, status_file, close_with_game, process):
    return f'''
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class VibesDpi {{
    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
}}
"@
[VibesDpi]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null

# WinForms' own $form.TopMost only wins against ordinary windows - it does
# NOT guarantee staying above every OTHER topmost window (Armello/Steam
# transiently asserting their own topmost/foreground during a relaunch, a
# loading screen, etc. can still bump this label behind them, and since
# .TopMost was only ever set once at Show() time it then stays buried for
# the rest of the run). Re-asserting via the real Win32 SetWindowPos with
# HWND_TOPMOST every timer tick (below) forces it back to the very front
# each time, regardless of what else grabbed topmost in the meantime.
$HWND_TOPMOST = [IntPtr](-1)
$SWP_NOMOVE = 0x0002
$SWP_NOSIZE = 0x0001
$SWP_NOACTIVATE = 0x0010

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

$screens = [System.Windows.Forms.Screen]::AllScreens
$bounds = $screens[{screen}].Bounds

$form = New-Object System.Windows.Forms.Form
$form.FormBorderStyle = "None"
$form.TopMost = $true
$form.ShowInTaskbar = $false
$form.StartPosition = "Manual"
$form.Size = New-Object System.Drawing.Size({width}, {height})
$form.Location = New-Object System.Drawing.Point(($bounds.X + {x}), ($bounds.Y + {y}))
$form.BackColor = [System.Drawing.Color]::FromArgb(15, 15, 15)

$label = New-Object System.Windows.Forms.Label
$label.Dock = "Fill"
$label.TextAlign = "MiddleLeft"
$label.Padding = New-Object System.Windows.Forms.Padding(14, 0, 0, 0)
$label.ForeColor = [System.Drawing.Color]::DeepSkyBlue
$label.Font = New-Object System.Drawing.Font("Consolas", 14, [System.Drawing.FontStyle]::Bold)
$label.Text = "(no status yet)"
$form.Controls.Add($label)

$lastText = ""
$seen = $false
$missing = 0
$timer = New-Object System.Windows.Forms.Timer
$timer.Interval = 200
$timer.Add_Tick({{
    $statusPath = "{status_file}"
    if (Test-Path $statusPath) {{
        $text = Get-Content -Raw $statusPath -ErrorAction SilentlyContinue
        if ($text -ne $null -and $text -ne $lastText) {{
            $label.Text = $text.Trim()
            $script:lastText = $text
        }}
    }}
    [VibesDpi]::SetWindowPos($form.Handle, $HWND_TOPMOST, 0, 0, 0, 0, ($SWP_NOMOVE -bor $SWP_NOSIZE -bor $SWP_NOACTIVATE)) | Out-Null
    if ({close_with_game}) {{
        if (Get-Process -Name {process} -ErrorAction SilentlyContinue) {{ $script:seen = $true; $script:missing = 0 }}
        elseif ($script:seen) {{ $script:missing++; if ($script:missing -ge 25) {{ $form.Close() }} }}
    }}
}})
$timer.Start()

$form.Show()
[System.Windows.Forms.Application]::Run($form)
'''


def is_running() -> bool:
    return bool(overlay_util.running_pids(NAME))


def start() -> bool:
    """Show the banner. Returns False (does nothing) if disabled in the config."""
    if not cfg.status_overlay("enabled"):
        return False
    overlay_util.start(NAME, _script(
        cfg.screen, cfg.status_overlay("x"), cfg.status_overlay("y"),
        cfg.status_overlay("width"), cfg.status_overlay("height"),
        cfg.temp_dir_windows + "\\vibes_status.txt",
        "$true" if cfg.status_overlay("close_when_game_closes") else "$false",
        cfg.game("process_name")))
    return True


def stop() -> None:
    overlay_util.stop(NAME)


def ensure_running() -> bool:
    """Start the banner if it isn't up. True means THIS call started it, so the
    caller is the one who should stop it when done."""
    if is_running():
        return False
    return start()


@contextmanager
def status_display():
    owns = ensure_running()
    try:
        yield
    finally:
        if owns:
            stop()


if __name__ == "__main__":
    cmd = sys.argv[1] if len(sys.argv) > 1 else "start"
    if cmd == "stop":
        stop(); print("Status overlay stopped.")
    else:
        print("Status overlay shown." if start() else "Status overlay is disabled in rig.config.json.")
