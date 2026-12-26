#!/usr/bin/env python3
"""
Calibration overlay: a pixel ruler (horizontal along the top, vertical along
the left) drawn over a screen, with a solid background strip behind the
numbers so they're readable over busy game art. Runs persistently (no
auto-close) until killed - used to read off screen coordinates by eye when
confirming a new click/crop region before hardcoding it anywhere.

Same bridge technique as desktop_automation.py (DPI-aware WinForms overlay,
TransparencyKey'd so only the ruler itself is opaque) - standalone rather
than importing that module, since this only ever runs as a one-off visual
aid, not part of the actual automation flow.

Run:  python3 overlay_ruler.py [screen_number]   (defaults to the configured screen)
Stop: python3 overlay_ruler.py stop
"""

import sys

import overlay_util
from rig_config import cfg

NAME = "overlay_ruler"
MINOR_STEP = 25
MAJOR_STEP = 100
STRIP_THICKNESS = 34

def _script(SCREEN_NUMBER):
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

$form.Add_Paint({{
    param($sender, $e)
    $g = $e.Graphics
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $w = $sender.Width
    $h = $sender.Height
    $stripBg = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(230, 20, 20, 20))
    $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::Red, 1)
    $textBrush = [System.Drawing.Brushes]::Yellow
    $font = New-Object System.Drawing.Font("Consolas", 9)

    $g.FillRectangle($stripBg, 0, 0, $w, {STRIP_THICKNESS})
    $g.FillRectangle($stripBg, 0, 0, {STRIP_THICKNESS}, $h)

    for ($x = 0; $x -lt $w; $x += {MINOR_STEP}) {{
        $tickLen = 8
        if ($x % {MAJOR_STEP} -eq 0) {{
            $tickLen = {STRIP_THICKNESS} - 2
            $g.DrawString([string]$x, $font, $textBrush, [float]($x + 2), [float]2)
        }}
        $g.DrawLine($pen, $x, 0, $x, $tickLen)
    }}

    for ($y = 0; $y -lt $h; $y += {MINOR_STEP}) {{
        $tickLen = 8
        if ($y % {MAJOR_STEP} -eq 0) {{
            $tickLen = {STRIP_THICKNESS} - 2
            $g.DrawString([string]$y, $font, $textBrush, [float]2, [float]($y + 2))
        }}
        $g.DrawLine($pen, 0, $y, $tickLen, $y)
    }}
}})

$form.Show()
[System.Windows.Forms.Application]::Run($form)
'''



def start(screen=None) -> None:
    overlay_util.start(NAME, _script(cfg.screen if screen is None else screen))


def stop() -> None:
    overlay_util.stop(NAME)


if __name__ == "__main__":
    arg = sys.argv[1] if len(sys.argv) > 1 else "start"
    if arg == "stop":
        stop(); print("Ruler stopped.")
    else:
        start(int(arg) if arg.isdigit() else None); print("Ruler shown. Stop it with: python3 overlay_ruler.py stop")
