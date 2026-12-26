#!/usr/bin/env python3
"""
Calibration overlay: draws thin outline rectangles at exact screen-relative
regions, to visually confirm proposed click/crop regions are aligned right
before hardcoding them anywhere. Same bridge technique as overlay_ruler.py
(DPI-aware WinForms overlay, TransparencyKey'd so only the outlines
themselves are opaque). Runs persistently (no auto-close) until killed,
same as the ruler - a fixed timeout kept expiring mid-conversation ("may
have disappeared by now"), so this always stays up until you kill it.

**Always draws every rectangle in ONE window/process, never one process
per rectangle.** Confirmed 2026-09-02: running this script multiple times
for multiple simultaneous rectangles only ever showed the LAST one -
TransparencyKey'd windows stacked on top of each other reveal the window
BEHIND them (the next one down in z-order), not the desktop/game beneath
the whole stack, so only the topmost (most-recently-launched) overlay's
own drawn content was ever visible; the earlier ones were silently hidden,
not actually gone. Multiple regions in a single Paint handler sidesteps
this entirely (same reason the ruler was never affected - it always drew
everything in one window to begin with).

Run: python3 overlay_confirm_target.py <x1> <y1> <x2> <y2> [<x1> <y1> <x2> <y2> ...] [screen_number]
  - Pass one or more x1/y1/x2/y2 groups (any number, in multiples of 4).
  - An odd leftover number at the end is the screen_number (default 6).
Stop it: python3 overlay_confirm_target.py stop

Examples:
  python3 overlay_confirm_target.py 100 100 200 200
  python3 overlay_confirm_target.py 100 100 200 200  300 300 400 400
  python3 overlay_confirm_target.py 100 100 200 200  300 300 400 400  6
"""

import sys

import overlay_util
from rig_config import cfg

NAME = "overlay_confirm"


def _parse(argv):
    args = [int(x) for x in argv]
    screen = cfg.screen
    if len(args) % 4 == 1:
        screen = args.pop()
    elif len(args) % 4 != 0:
        raise SystemExit(f"Got {len(args)} values - need x1 y1 x2 y2 per rectangle, optionally plus a trailing screen number.")
    return [tuple(args[i:i + 4]) for i in range(0, len(args), 4)], screen


def _script(SCREEN_NUMBER, rects_ps):
    return f'''
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class VibesDpi {{
    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
}}
"@
[VibesDpi]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

$screens = [System.Windows.Forms.Screen]::AllScreens
$bounds = $screens[{SCREEN_NUMBER}].Bounds

$form = New-Object System.Windows.Forms.Form
$form.FormBorderStyle = "None"
$form.TopMost = $true
$form.ShowInTaskbar = $false
$form.StartPosition = "Manual"
$form.Size = New-Object System.Drawing.Size($bounds.Width, $bounds.Height)
$form.Location = New-Object System.Drawing.Point($bounds.X, $bounds.Y)

$transparentKey = [System.Drawing.Color]::FromArgb(255, 1, 2, 3)
$form.BackColor = $transparentKey
$form.TransparencyKey = $transparentKey

$rects = @({rects_ps})

$form.Add_Paint({{
    param($sender, $e)
    $g = $e.Graphics
    $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::Red, 2)
    foreach ($r in $rects) {{
        $g.DrawRectangle($pen, $r[0], $r[1], $r[2], $r[3])
    }}
}})

$form.Show()
[System.Windows.Forms.Application]::Run($form)
'''



def start(rects, screen=None) -> None:
    rects_ps = ",".join(f"@({x1},{y1},{x2 - x1},{y2 - y1})" for x1, y1, x2, y2 in rects)
    overlay_util.start(NAME, _script(cfg.screen if screen is None else screen, rects_ps))


def stop() -> None:
    overlay_util.stop(NAME)


if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] == "stop":
        stop(); print("Outlines stopped.")
    elif len(sys.argv) < 5:
        print(__doc__)
    else:
        rects, screen = _parse(sys.argv[1:])
        start(rects, screen)
        for x1, y1, x2, y2 in rects:
            print(f"Outline shown: x {x1}-{x2}, y {y1}-{y2}.")
        print("Stop it with: python3 overlay_confirm_target.py stop")
