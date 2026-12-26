#!/usr/bin/env python3
"""
Sanity check that the Armello window is still exactly where every hardcoded
screen coordinate in this project assumes it is. All of stack_deck.py,
armello_test_flow.py, cycle_turn.py, grant_followers.py, open_inventory.py,
show_hero_card.py, capture_card.py etc. hardcode click/crop points relative
to screen 6's own origin (0,0) - they only work because the Armello window
itself sits flush at screen 6's top-left, filling it exactly. If the window
is ever manually dragged, resized, or un-maximized, every one of those
coordinates silently points at the wrong thing on screen - no error, just
wrong clicks/crops.

Baseline confirmed live 2026-09-02 (DPI-aware GetWindowRect - see
desktop_automation.py's own docstring on why every Windows-bridge script
must set SetProcessDpiAwarenessContext or coordinates come back scaled and
wrong):
  Armello window rect: Left=0, Top=0, Width=3862, Height=2216
  Screen 6 bounds:      X=0,    Y=0,   Width=3840, Height=2160
The window rect is very slightly larger than the monitor bounds (+22 width,
+56 height) - a normal invisible resize-border/shadow Windows adds to
non-exclusive-fullscreen windows, not a real offset. The only thing that
actually matters for our coordinates: Left==0 and Top==0, i.e. the window's
visible top-left is flush with screen 6's own top-left. That's the one
invariant this checks.

CLI usage: python3 check_armello_window.py
Exits 0 and prints OK if aligned, exits 1 and prints the mismatch if not.
"""

from __future__ import annotations

import re
import subprocess
import sys

from rig_config import cfg

EXPECTED_LEFT = 0
EXPECTED_TOP = 0
ARMELLO_SCREEN = cfg.screen

_POWERSHELL_SCRIPT = r"""
Add-Type -TypeDefinition @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public delegate bool VibesEnumWindowsProc(IntPtr hWnd, IntPtr lParam);
public class VibesWindowCheck {
    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")]
    public static extern bool EnumWindows(VibesEnumWindowsProc enumProc, IntPtr lParam);
    [DllImport("user32.dll")]
    public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
}
public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
"@

[VibesWindowCheck]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null

$hwnd = [IntPtr]::Zero
$callback = {
    param($h, $l)
    $sb = New-Object System.Text.StringBuilder 256
    [VibesWindowCheck]::GetWindowText($h, $sb, 256) | Out-Null
    if ([VibesWindowCheck]::IsWindowVisible($h) -and $sb.ToString() -eq "Armello") {
        $script:hwnd = $h
        return $false
    }
    return $true
}
[VibesWindowCheck]::EnumWindows($callback, [IntPtr]::Zero) | Out-Null

if ($hwnd -eq [IntPtr]::Zero) {
    Write-Output "NOTFOUND"
} else {
    $rect = New-Object RECT
    [VibesWindowCheck]::GetWindowRect($hwnd, [ref]$rect) | Out-Null
    Write-Output "Left=$($rect.Left) Top=$($rect.Top) Right=$($rect.Right) Bottom=$($rect.Bottom)"
}
"""


class ArmelloWindowMisaligned(Exception):
    """Raised when the Armello window has moved off screen 6's origin -
    every hardcoded screen coordinate in this project is now suspect until
    the window is put back (or everything is recalibrated)."""


def get_armello_window_rect() -> tuple[int, int, int, int] | None:
    """Returns (left, top, right, bottom) in DPI-aware screen coordinates,
    or None if the Armello window isn't currently open."""
    result = subprocess.run(["powershell.exe", "-Command", _POWERSHELL_SCRIPT], capture_output=True, text=True)
    if result.returncode != 0:
        raise RuntimeError(f"check_armello_window PowerShell call failed:\n{result.stderr}")
    out = result.stdout.strip()
    if out == "NOTFOUND":
        return None
    m = re.search(r"Left=(-?\d+) Top=(-?\d+) Right=(-?\d+) Bottom=(-?\d+)", out)
    if not m:
        raise RuntimeError(f"Unexpected output from check_armello_window: {out!r}")
    return tuple(int(g) for g in m.groups())  # type: ignore[return-value]


def check_armello_window_position() -> None:
    """Raises ArmelloWindowMisaligned if the Armello window's top-left isn't
    flush with screen 6's origin (0,0). Raises RuntimeError if the window
    isn't open at all - can't check alignment of a window that doesn't exist."""
    rect = get_armello_window_rect()
    if rect is None:
        raise RuntimeError("Armello window not found - can't check its position (is the game running?).")

    left, top, right, bottom = rect
    if left != EXPECTED_LEFT or top != EXPECTED_TOP:
        raise ArmelloWindowMisaligned(
            f"Armello window top-left is ({left}, {top}), expected ({EXPECTED_LEFT}, {EXPECTED_TOP}) - "
            f"it's been moved. Every hardcoded screen-{ARMELLO_SCREEN} coordinate in this project is now "
            f"wrong until the window is put back flush with screen {ARMELLO_SCREEN}'s top-left."
        )
    print(f"OK: Armello window top-left is ({left}, {top}) - flush with screen {ARMELLO_SCREEN}'s origin, as expected. "
          f"(Full rect: {rect})")


if __name__ == "__main__":
    try:
        check_armello_window_position()
    except (ArmelloWindowMisaligned, RuntimeError) as e:
        print(f"MISALIGNED: {e}")
        sys.exit(1)
