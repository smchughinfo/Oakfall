#!/usr/bin/env python3
"""
Standalone watcher: keeps the BepInEx console window minimized so it can
never sit on top of Armello's own window and cover a calibration region
(confirmed 2026-09-02: it was sitting at (76,76)-(1444,852), directly
overlapping EYEBALL_REGION=(75,100,125,150) in armello_test_flow.py - if it
happens to be topmost right when step_2 polls, the eyeball check would
never match and the attempt times out).

A standalone poller, not a fix baked into armello_test_flow.py, because
this needs to run ALONGSIDE an already-running vanity_check.py process -
editing the .py source doesn't affect a process that already imported it
(Python doesn't hot-reload), so this is the only way to protect a run
that's already in progress. armello_test_flow.py itself should still get
the permanent fix for future runs - this script is the stopgap for the
current one.

BepInEx respawns a fresh console window on every single game relaunch, so
this polls continuously rather than fixing it once.

Run standalone: python3 minimize_bepinex_console.py
Stop it: Ctrl+C, or kill the PID printed on start.
"""

import subprocess
import sys
import time

POLL_SECONDS = 2

_SCRIPT = r'''
Add-Type -TypeDefinition @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public delegate bool VibesEnumWindowsProc(IntPtr hWnd, IntPtr lParam);
public class VibesBepMin {
    [DllImport("user32.dll")]
    public static extern bool EnumWindows(VibesEnumWindowsProc enumProc, IntPtr lParam);
    [DllImport("user32.dll")]
    public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
}
"@
$SW_MINIMIZE = 6
$script:found = $false
$callback = {
    param($h, $l)
    $sb = New-Object System.Text.StringBuilder 256
    [VibesBepMin]::GetWindowText($h, $sb, 256) | Out-Null
    $title = $sb.ToString()
    if ([VibesBepMin]::IsWindowVisible($h) -and $title -like "*BepInEx*") {
        [VibesBepMin]::ShowWindow($h, $SW_MINIMIZE) | Out-Null
        $script:found = $true
    }
    return $true
}
[VibesBepMin]::EnumWindows($callback, [IntPtr]::Zero) | Out-Null
Write-Output $script:found
'''


def _minimize_once() -> bool:
    result = subprocess.run(["powershell.exe", "-Command", _SCRIPT], capture_output=True, text=True)
    return result.stdout.strip() == "True"


if __name__ == "__main__":
    print(f"Watching for the BepInEx console window every {POLL_SECONDS}s, minimizing it whenever visible...")
    try:
        while True:
            _minimize_once()
            time.sleep(POLL_SECONDS)
    except KeyboardInterrupt:
        print("Stopped.")
        sys.exit(0)
