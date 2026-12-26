#!/usr/bin/env python3
"""
Desktop automation primitives for scripting Armello (or Steam, or anything
else on the Windows desktop) from this WSL environment.

Armello is a Windows app; this script runs under WSL. The bridge is
powershell.exe, which WSL can invoke directly - every function here shells
out to it and drives Win32 through a small embedded C# snippet
(System.Windows.Forms for screen/cursor positioning, the legacy user32
mouse_event/keybd_event functions for the actual click/keystroke). This is
the same technique the vibes MCP server already uses for its take_screenshot
tool (see ../../MCP/Tools/Utility.py) - this module is the standalone,
no-MCP-required version, so it can be run as a plain script or imported by a
larger automation flow without needing an interactive Claude session.

Coordinates everywhere are screen-relative (origin at that screen's own
top-left, matching what screenshot() returns for the same screen_number) -
not raw multi-monitor virtual-desktop coordinates. The screen's own offset
within the virtual desktop is resolved internally via
System.Windows.Forms.Screen.AllScreens[n].Bounds.

mouse_event/keybd_event are the legacy (pre-SendInput) Win32 input APIs.
They work for normal desktop apps and most games, but a game that reads
raw/DirectInput devices directly can ignore synthetic input entirely - if a
click visibly moves the cursor but nothing in-game responds, that's the
likely cause, not a coordinate bug. Confirmed working against the Windows
desktop (icon hover tooltip + F2 rename box) and against Armello's own
window (focus-on-click, SetForegroundWindow) as of 2026-08-29.

Every PowerShell call goes through _run_powershell(), which prepends a
per-process DPI-awareness fix - see that function's comment for why. Without
it, screenshots of a scaled, GPU-composited display can come back both at
the wrong resolution AND showing stale content, which looks exactly like a
"screenshot tool is broken" bug rather than a DPI setting.

CLI usage (for manual poking, not required for importing the functions):
    python3 desktop_automation.py screenshot 0 out.png
    python3 desktop_automation.py click 100 200 0
    python3 desktop_automation.py key ENTER
"""

from __future__ import annotations

import subprocess
import sys
import time
from datetime import datetime
from pathlib import Path

from PIL import Image, ImageChops

# Windows temp dir, as seen from WSL. powershell.exe writes here via $env:TEMP;
# this is the WSL-side mount of the same directory. Single-user assumption,
# matches the rest of this repo's Windows-bridge tooling.
from rig_config import cfg
WSL_TEMP_DIR = cfg.temp_dir_wsl

# Shared with status_overlay.py, which polls this file and displays its
# contents on-screen - so a human watching knows exactly which step an
# automation run is on, and exactly where it got stuck if it does.
STATUS_FILE = WSL_TEMP_DIR / "vibes_status.txt"


def set_status(text: str) -> None:
    """Publish the current automation step for status_overlay.py to display.
    A no-op if the overlay isn't running - just writes a file."""
    STATUS_FILE.write_text(text)

# Shared C# snippet: the legacy user32 input functions. Simpler to marshal
# than SendInput's struct layout, which is why the vibes MCP server's
# DesktopControl.py tools use the same pair.
_INPUT_TYPE_CSHARP = '''
using System;
using System.Runtime.InteropServices;
public class VibesInput {
    [DllImport("user32.dll")]
    public static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, UIntPtr dwExtraInfo);
    [DllImport("user32.dll")]
    public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
}
'''

_NAMED_VK = {
    "ENTER": 0x0D, "RETURN": 0x0D, "ESC": 0x1B, "ESCAPE": 0x1B,
    "TAB": 0x09, "SPACE": 0x20, "BACKSPACE": 0x08, "DELETE": 0x2E,
    "UP": 0x26, "DOWN": 0x28, "LEFT": 0x25, "RIGHT": 0x27,
    "F1": 0x70, "F2": 0x71, "F3": 0x72, "F4": 0x73, "F5": 0x74,
}


def _vk_code(key: str) -> int:
    name = key.strip().upper()
    if name in _NAMED_VK:
        return _NAMED_VK[name]
    if len(name) == 1:
        return ord(name)
    raise ValueError(f"Unrecognized key: {key!r}")


# Every script gets this prepended. Without it, powershell.exe is not
# per-monitor-DPI-aware, and Windows silently gives it a scaled AND
# apparently stale-cached view of any GPU-composited window (confirmed
# 2026-08-29: Armello's screen read back as 2560x1440 with a screenshot stuck
# on an old menu frame, when the real display is 3840x2160 at 150% scaling
# and the game had moved on to its actual main menu). Screen.Bounds,
# CopyFromScreen, PrintWindow, and Cursor.Position all key off this same
# process-wide DPI-awareness setting, so screenshot()/click() would silently
# disagree on the coordinate space if only one of them set it - it has to be
# applied once, centrally, to every script.
_DPI_AWARENESS_FIX = '''
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class VibesDpi {
    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
}
"@
[VibesDpi]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
'''


def _run_powershell(script: str) -> str:
    """Run a PowerShell script (passed as a literal arg, no shell involved -
    embedded double quotes in `script` need no escaping) and return stdout.
    DPI-awareness is prepended automatically - see _DPI_AWARENESS_FIX."""
    full_script = _DPI_AWARENESS_FIX + script
    result = subprocess.run(["powershell.exe", "-Command", full_script], capture_output=True, text=True)
    if result.returncode != 0:
        raise RuntimeError(f"PowerShell failed:\n{result.stderr}")
    return result.stdout.strip()


def screenshot(screen_number: int = 0) -> Path:
    """Capture the given screen and return the WSL-side path to the saved PNG."""
    timestamp = datetime.now().strftime("%Y%m%d_%H%M%S_%f")
    filename = f"desktop_automation_screen{screen_number}_{timestamp}.png"
    windows_path = f"$env:TEMP\\{filename}"

    script = f'''
    Add-Type -AssemblyName System.Windows.Forms
    Add-Type -AssemblyName System.Drawing

    $screens = [System.Windows.Forms.Screen]::AllScreens
    if ({screen_number} -ge $screens.Count) {{
        Write-Error "Screen {screen_number} not found. Available: 0 to $($screens.Count - 1)"
        exit 1
    }}
    $bounds = $screens[{screen_number}].Bounds
    $bitmap = New-Object System.Drawing.Bitmap($bounds.Width, $bounds.Height)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
    $bitmap.Save("{windows_path}", [System.Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    $graphics.Dispose()
    '''
    _run_powershell(script)
    return WSL_TEMP_DIR / filename


def crop_region(image_path: Path, x1: int, y1: int, x2: int, y2: int) -> Path:
    """Crop a screenshot to a pixel box (screen-relative, same origin as the
    screenshot it came from) and save it alongside the original. Used to pull
    out just a small reference region (e.g. one icon) for a stable-region
    check instead of comparing entire screenshots."""
    img = Image.open(image_path)
    cropped = img.crop((x1, y1, x2, y2))
    out_path = image_path.with_name(f"{image_path.stem}_crop_{x1}_{y1}_{x2}_{y2}{image_path.suffix}")
    cropped.save(out_path)
    return out_path


def move_cursor(x: int, y: int, screen_number: int = 0) -> None:
    """Move the cursor to (x, y) on `screen_number` WITHOUT clicking - for
    triggering hover-only UI (tooltips, hover-reveal panels) without risking
    an unwanted click landing on the game board. Coordinates are
    screen-relative, same origin as screenshot()'s output for that screen."""
    script = f'''
    Add-Type -AssemblyName System.Windows.Forms
    Add-Type -AssemblyName System.Drawing

    $screens = [System.Windows.Forms.Screen]::AllScreens
    if ({screen_number} -ge $screens.Count) {{
        Write-Error "Screen {screen_number} not found. Available: 0 to $($screens.Count - 1)"
        exit 1
    }}
    $bounds = $screens[{screen_number}].Bounds
    $targetX = $bounds.X + {x}
    $targetY = $bounds.Y + {y}
    [System.Windows.Forms.Cursor]::Position = New-Object System.Drawing.Point($targetX, $targetY)
    '''
    _run_powershell(script)


def click(x: int, y: int, screen_number: int = 0, button: str = "left") -> None:
    """Move the cursor to (x, y) on `screen_number` and click. Coordinates
    are screen-relative, same origin as screenshot()'s output for that screen."""
    down_flag, up_flag = ("0x0008", "0x0010") if button == "right" else ("0x0002", "0x0004")
    script = f'''
    Add-Type -AssemblyName System.Windows.Forms
    Add-Type -AssemblyName System.Drawing
    Add-Type -TypeDefinition @"
{_INPUT_TYPE_CSHARP}
"@

    $screens = [System.Windows.Forms.Screen]::AllScreens
    if ({screen_number} -ge $screens.Count) {{
        Write-Error "Screen {screen_number} not found. Available: 0 to $($screens.Count - 1)"
        exit 1
    }}
    $bounds = $screens[{screen_number}].Bounds
    $targetX = $bounds.X + {x}
    $targetY = $bounds.Y + {y}
    [System.Windows.Forms.Cursor]::Position = New-Object System.Drawing.Point($targetX, $targetY)
    Start-Sleep -Milliseconds 50
    [VibesInput]::mouse_event({down_flag}, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 50
    [VibesInput]::mouse_event({up_flag}, 0, 0, 0, [UIntPtr]::Zero)
    '''
    _run_powershell(script)


def send_key(key: str) -> None:
    """Send one keystroke to whichever window currently has focus."""
    vk = _vk_code(key)
    script = f'''
    Add-Type -TypeDefinition @"
{_INPUT_TYPE_CSHARP}
"@
    [VibesInput]::keybd_event({vk}, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 50
    [VibesInput]::keybd_event({vk}, 0, 0x0002, [UIntPtr]::Zero)
    '''
    _run_powershell(script)


def wait_for_window_and_focus(process_name: str | None = None, title_equals: str | None = None, timeout_seconds: float = 60.0, poll_seconds: float = 1.0) -> str:
    """Wait for a window to exist, then bring it to the foreground via
    SetForegroundWindow.

    Deliberately not coordinate-based, unlike click() - it doesn't matter
    which screen the window is on, where it sits, or what's stacked on top
    of it. That's the whole reason to prefer this over "click the title bar":
    a click needs the title bar to be visible and at a known spot; this
    works even if the window is fully covered or minimized.

    Pass `title_equals` for an exact-title window search via EnumWindows -
    this is the reliable option and what you want whenever you know the
    exact title. Confirmed 2026-08-29 against Armello: .NET's
    Process.MainWindowHandle is NOT reliable here - Armello's single process
    owns two top-level windows (the BepInEx console, title "BepInEx ... -
    armello", and the real game window, title "Armello"), and
    MainWindowHandle stayed locked onto the console's handle even minutes
    after the real game window existed and was visible on screen. Searching
    by process name alone (`process_name`, no title) still uses
    MainWindowHandle and inherits that problem - only use it for
    single-window apps.

    Returns the focused window's title. Raises RuntimeError (via
    _run_powershell) if no matching window appears within timeout_seconds.

    Uses the AttachThreadInput workaround around SetForegroundWindow (see
    inline comment below) - confirmed 2026-09-03 that a plain
    SetForegroundWindow call from this background PowerShell process could
    silently fail to actually raise the window (no error, window just
    stayed behind whatever Sean was using), because Windows restricts that
    API to the current foreground process's own thread by default.
    """
    if not process_name and not title_equals:
        raise ValueError("Must provide process_name and/or title_equals")

    if title_equals:
        # EnumWindows + GetWindowText - finds ANY top-level window with this
        # exact title, regardless of which window its owning process's
        # MainWindowHandle happens to point at.
        find_snippet = f'''
        $hwnd = [IntPtr]::Zero
        $callback = {{
            param($h, $l)
            $sb = New-Object System.Text.StringBuilder 256
            [VibesWindow]::GetWindowText($h, $sb, 256) | Out-Null
            if ([VibesWindow]::IsWindowVisible($h) -and $sb.ToString() -eq "{title_equals}") {{
                $script:hwnd = $h
                return $false
            }}
            return $true
        }}
        [VibesWindow]::EnumWindows($callback, [IntPtr]::Zero) | Out-Null
        $found = $hwnd
        '''
    else:
        find_snippet = f'''
        $proc = Get-Process -Name "{process_name}" -ErrorAction SilentlyContinue | Where-Object {{ $_.MainWindowHandle -ne 0 }} | Select-Object -First 1
        $found = if ($proc) {{ $proc.MainWindowHandle }} else {{ [IntPtr]::Zero }}
        '''

    label = title_equals or process_name
    script = f'''
    Add-Type -TypeDefinition @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public delegate bool VibesEnumWindowsProc(IntPtr hWnd, IntPtr lParam);
public class VibesWindow {{
    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")]
    public static extern bool EnumWindows(VibesEnumWindowsProc enumProc, IntPtr lParam);
    [DllImport("user32.dll")]
    public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
    [DllImport("user32.dll")]
    public static extern int GetWindowTextLength(IntPtr hWnd);
    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr lpdwProcessId);
    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")]
    public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
    [DllImport("user32.dll")]
    public static extern bool BringWindowToTop(IntPtr hWnd);
}}
"@

    $deadline = (Get-Date).AddSeconds({timeout_seconds})
    $found = [IntPtr]::Zero
    while ((Get-Date) -lt $deadline) {{
{find_snippet}
        if ($found -ne [IntPtr]::Zero) {{ break }}
        Start-Sleep -Milliseconds {int(poll_seconds * 1000)}
    }}
    if ($found -eq [IntPtr]::Zero) {{
        Write-Error "Timed out waiting for a window matching '{label}'"
        exit 1
    }}
    # Plain SetForegroundWindow can be SILENTLY BLOCKED by Windows - a
    # well-known OS restriction that only lets the CURRENT foreground
    # process's own thread hand focus to someone else; a call from an
    # unrelated background process (this PowerShell script) can be ignored
    # with no error at all. Confirmed real 2026-09-03 ("it keeps loading
    # beneath other windows"). Standard workaround: temporarily attach our
    # thread's input state to the current foreground window's thread
    # (AttachThreadInput), which makes us "count" as the same input source
    # for the purposes of this restriction, then detach right after.
    [VibesWindow]::ShowWindow($found, 9) | Out-Null
    $curForeground = [VibesWindow]::GetForegroundWindow()
    $foreThread = [VibesWindow]::GetWindowThreadProcessId($curForeground, [IntPtr]::Zero)
    $curThread = [VibesWindow]::GetCurrentThreadId()
    $attached = $false
    if ($foreThread -ne 0 -and $foreThread -ne $curThread) {{
        $attached = [VibesWindow]::AttachThreadInput($curThread, $foreThread, $true)
    }}
    [VibesWindow]::BringWindowToTop($found) | Out-Null
    [VibesWindow]::SetForegroundWindow($found) | Out-Null
    if ($attached) {{
        [VibesWindow]::AttachThreadInput($curThread, $foreThread, $false) | Out-Null
    }}
    $len = [VibesWindow]::GetWindowTextLength($found)
    $sb = New-Object System.Text.StringBuilder ($len + 1)
    [VibesWindow]::GetWindowText($found, $sb, $sb.Capacity) | Out-Null
    Write-Host $sb.ToString()
    '''
    return _run_powershell(script)


_SAVE_RESTORE_TYPEDEF = '''
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class VibesUserContext {
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")]
    public static extern bool BringWindowToTop(IntPtr hWnd);
    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr lpdwProcessId);
    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")]
    public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out POINT lpPoint);
    [DllImport("user32.dll")]
    public static extern bool SetCursorPos(int X, int Y);
}
public struct POINT { public int X; public int Y; }
"@
'''


def save_user_context() -> tuple[int, int, int]:
    """Captures whichever window currently has focus and where the mouse
    cursor sits, so a caller can put both back afterward and not leave the
    user's own work disrupted by automation grabbing the mouse/focus out
    from under them (Sean, 2026-09-03: "if im typing on another screen...
    problem is i cant really multitask"). Call this BEFORE the first click/
    focus call of an automated sequence, and pass the result to
    restore_user_context() after the LAST one - not around every individual
    click, which would just make the cursor visibly jump back and forth.

    Returns (hwnd, x, y) as plain ints (opaque - only meaningful as the
    argument to restore_user_context()). hwnd may be 0 if there was no
    foreground window at all (rare - just means restore will skip
    re-focusing and only replace the cursor position).
    """
    script = _SAVE_RESTORE_TYPEDEF + '''
    $hwnd = [VibesUserContext]::GetForegroundWindow()
    $pt = New-Object POINT
    [VibesUserContext]::GetCursorPos([ref]$pt) | Out-Null
    Write-Host "$($hwnd.ToInt64()),$($pt.X),$($pt.Y)"
    '''
    result = _run_powershell(script)
    hwnd_str, x_str, y_str = result.strip().split(",")
    return int(hwnd_str), int(x_str), int(y_str)


def restore_user_context(ctx: tuple[int, int, int]) -> None:
    """Restores a (hwnd, x, y) captured by save_user_context() - refocuses
    that window (via the same AttachThreadInput workaround
    wait_for_window_and_focus uses, since the same foreground-lock
    restriction applies here) and moves the cursor back. Safe to call with
    a stale/closed hwnd - SetForegroundWindow on an invalid handle just
    fails quietly, the cursor still gets restored."""
    hwnd, x, y = ctx
    script = _SAVE_RESTORE_TYPEDEF + f'''
    $target = [IntPtr]{hwnd}
    if ($target -ne [IntPtr]::Zero) {{
        $curForeground = [VibesUserContext]::GetForegroundWindow()
        $foreThread = [VibesUserContext]::GetWindowThreadProcessId($curForeground, [IntPtr]::Zero)
        $curThread = [VibesUserContext]::GetCurrentThreadId()
        $attached = $false
        if ($foreThread -ne 0 -and $foreThread -ne $curThread) {{
            $attached = [VibesUserContext]::AttachThreadInput($curThread, $foreThread, $true)
        }}
        [VibesUserContext]::BringWindowToTop($target) | Out-Null
        [VibesUserContext]::SetForegroundWindow($target) | Out-Null
        if ($attached) {{
            [VibesUserContext]::AttachThreadInput($curThread, $foreThread, $false) | Out-Null
        }}
    }}
    [VibesUserContext]::SetCursorPos({x}, {y}) | Out-Null
    '''
    _run_powershell(script)


def images_equal(path_a: Path, path_b: Path, tolerance: int = 3) -> bool:
    """True if two screenshots are the same, allowing tiny per-pixel drift
    (video noise, cursor blink) up to `tolerance` average channel difference.
    Images of different sizes are never equal."""
    img_a = Image.open(path_a).convert("RGB")
    img_b = Image.open(path_b).convert("RGB")
    if img_a.size != img_b.size:
        return False
    diff = ImageChops.difference(img_a, img_b)
    # Mean over all pixels/channels - a handful of very-different pixels
    # (e.g. a blinking cursor) won't trip this, a real state change will.
    # Image.histogram() concatenates one 256-bin histogram per band, so the
    # per-band value has to be recovered with `% 256` before weighting.
    histogram = diff.histogram()
    num_bands = len(img_a.getbands())
    total_pixels = img_a.size[0] * img_a.size[1] * num_bands
    weighted_sum = sum((idx % 256) * count for idx, count in enumerate(histogram))
    return (weighted_sum / total_pixels) <= tolerance


def images_equal_exact(path_a: Path, path_b: Path) -> bool:
    """True only if two images are byte-for-byte identical pixels (tolerance
    0, not images_equal()'s fuzzy default). Use this where a fuzzy match
    risks a false positive against visually-similar-but-different UI states -
    confirmed 2026-09-02: the "END TURN" button and the "fast-forward" button
    that briefly replaces it share a similar gold/tan palette, so an
    approximate match on that region could mistake one for the other."""
    img_a = Image.open(path_a).convert("RGB")
    img_b = Image.open(path_b).convert("RGB")
    if img_a.size != img_b.size:
        return False
    return list(img_a.getdata()) == list(img_b.getdata())


def wait_until_stable(screen_number: int = 0, tolerance: int = 3, poll_seconds: float = 0.5, stable_polls: int = 2, timeout_seconds: float = 15.0) -> Path:
    """Poll screenshots until the screen stops changing (useful after a click
    that triggers a loading/transition animation) and return the final one."""
    deadline = time.monotonic() + timeout_seconds
    last = screenshot(screen_number)
    matches = 0
    while time.monotonic() < deadline:
        time.sleep(poll_seconds)
        current = screenshot(screen_number)
        if images_equal(last, current, tolerance):
            matches += 1
            if matches >= stable_polls:
                return current
        else:
            matches = 0
        last = current
    return last


if __name__ == "__main__":
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(1)

    cmd = sys.argv[1]
    if cmd == "screenshot":
        screen_number = int(sys.argv[2]) if len(sys.argv) > 2 else 0
        out_path = screenshot(screen_number)
        if len(sys.argv) > 3:
            Path(sys.argv[3]).write_bytes(out_path.read_bytes())
            print(sys.argv[3])
        else:
            print(out_path)
    elif cmd == "click":
        x, y = int(sys.argv[2]), int(sys.argv[3])
        screen_number = int(sys.argv[4]) if len(sys.argv) > 4 else 0
        click(x, y, screen_number)
        print(f"Clicked ({x}, {y}) on screen {screen_number}")
    elif cmd == "key":
        send_key(sys.argv[2])
        print(f"Sent key {sys.argv[2]}")
    else:
        print(f"Unknown command: {cmd}")
        print(__doc__)
        sys.exit(1)
