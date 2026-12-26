#!/usr/bin/env python3
"""
The Old Oak Fell card-testing flow: script Armello from "just launched" to
"hand drawn, ready to check a card" so testing the 17 live cards doesn't
require manually clicking through the game every time.

Built one step at a time with Sean watching (screenshotting after each step
before moving to the next), not written speculatively - every function below
is confirmed against the real game, and its docstring says what was actually
observed when it was added. If a step stops matching reality (Armello
patches its UI, a menu moves), fix that step in place; the ones after it
should keep working unchanged.

Run standalone: python3 armello_test_flow.py - runs run_full_flow(), the
complete cold kill-relaunch-through-END-TURN-banner sequence, retrying from
a fresh cold start (not resuming) up to 3 times if any attempt doesn't reach
the END TURN banner within 120s. See run_full_flow()'s docstring for why.
"""

import subprocess
import time
from pathlib import Path

import status_overlay
from rig_config import cfg
from desktop_automation import wait_for_window_and_focus, set_status, screenshot, crop_region, images_equal, click, save_user_context, restore_user_context

ARMELLO_STEAM_APPID = cfg.game("steam_app_id")

ARMELLO_PROCESS = cfg.game("process_name")
ARMELLO_TITLE = cfg.game("window_title")
ARMELLO_SCREEN = cfg.screen

# The eyeball badge in the main menu's top-left corner - confirmed 2026-08-29
# to sit at these screen-relative coordinates (post DPI-fix) and to be
# stable to within tolerance=15 despite a faint shimmer/glow animation on
# it (see chat history: 10-shot test averaged mean_diff 3.4-5.4 at rest,
# while an unrelated region diffed at ~60 - 15 clears the shimmer with a
# comfortable margin below any real content change).
EYEBALL_REGION = cfg.region("main_menu_eyeball")
EYEBALL_TOLERANCE = cfg.tolerance("main_menu")
MAIN_MENU_BASELINE = cfg.baseline("main_menu")

# The "CHOOSE A QUEST" banner - confirmed 2026-08-29 at these coordinates
# (deliberately clips the left/right ends of the banner scroll graphic and
# just keeps the text - "good enough for automation" per Sean, no need for
# the whole banner). Reusing EYEBALL_TOLERANCE's value rather than
# re-running the 10-shot stability test done for the eyeball region - same
# ballpark of mostly-static art with a small amount of ambient shimmer, and
# the margin below "genuinely different screen" (~60 mean_diff, see step_2)
# is wide enough to not need re-proving per region.
QUEST_BANNER_REGION = cfg.region("quest_banner")
QUEST_BANNER_TOLERANCE = cfg.tolerance("quest_banner")
QUEST_BANNER_BASELINE = cfg.baseline("quest_banner")

# The "END TURN" button text - confirmed 2026-08-29. Sean flagged this
# region's colors shift subtly (button glow/highlight animation), so it
# uses the same tolerance as the other two rather than a tighter one - "may
# need to be a bit fuzzy."  This is the last checkpoint in the flow: once it
# matches, the board has fully loaded and we're truly ready.
#
# Widened 2026-09-02: the original (3550,1900,3700,1915) region was only
# 15px tall - confirmed via pixel bounding-box analysis that it only ever
# captured the TOP ~23px of the actual ~50px-tall glyphs (1892-1942), i.e.
# it was already marginal on a lucky day-time capture and had almost no
# margin for any vertical drift. This surfaced as a real failure at NIGHT
# specifically (Armello's Day/Night cycle re-renders this banner with a
# different background/icon - moon vs sun - and apparently a slightly
# different exact glyph position), where cycle_turn's END-TURN-reappeared
# check kept timing out even though the button was genuinely present,
# functional, and confirmed by screenshot/tooltip. Re-measured from real
# pixels (bright-white-text bounding box) with margin.
END_TURN_REGION = cfg.region("end_turn")
END_TURN_TOLERANCE = cfg.tolerance("end_turn")
# Armello's Day/Night cycle changes this banner's background/icon enough
# that the day baseline alone doesn't match at night (see above) - match
# against EITHER via END_TURN_BASELINES (plural, checked in step_11 and by
# cycle_turn.py) rather than trying to find one baseline that fits both.
END_TURN_BASELINES = tuple(cfg.baselines("end_turn"))  # day and night

# Full-flow retry policy (see run_full_flow). Confirmed 2026-08-29 that a
# healthy run reaches the main menu in seconds and the whole flow well
# under a minute, so 120s is a generous per-attempt budget, not a tight one.
FULL_FLOW_TIMEOUT_SECONDS = cfg.timing("full_flow_timeout")
MAX_ATTEMPTS = cfg.timing("full_flow_attempts")


def step_1_focus_armello_window(timeout_seconds: float = cfg.timing("step_timeout")) -> None:
    """Wait for Armello's actual game window to exist, then bring it to the
    foreground.

    Confirmed 2026-08-29: after Steam launched Armello, three windows were
    stacked on screen 6 (Armello itself, a BepInEx console, and Steam's
    store page). This step reliably raises Armello above both, without
    needing to know screen number or window position - it goes through
    Win32's SetForegroundWindow on Armello's own window handle rather than
    clicking a title-bar coordinate, so it doesn't care what's on top or
    where the window is.

    Also confirmed 2026-08-29 (second run): matching on process name alone
    isn't enough - right after launch, the BepInEx console (same process
    name "armello", title "BepInEx ... - armello") gets a window handle
    before the real game window does, so this step was grabbing the console
    instead. Fixed by requiring an exact title match ("Armello"), not just
    "some window belonging to this process."
    """
    set_status("Step 1: waiting for the Armello window to open...")
    title = wait_for_window_and_focus(ARMELLO_PROCESS, title_equals=ARMELLO_TITLE, timeout_seconds=timeout_seconds)
    set_status(f"Step 1: focused window '{title}'.")
    print(f"Focused window: {title}")
    _minimize_bepinex_console()


_MINIMIZE_BEPINEX_SCRIPT = r'''
Add-Type -TypeDefinition @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public delegate bool VibesEnumWindowsProc(IntPtr hWnd, IntPtr lParam);
public class VibesBepMinFlow {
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
$callback = {
    param($h, $l)
    $sb = New-Object System.Text.StringBuilder 256
    [VibesBepMinFlow]::GetWindowText($h, $sb, 256) | Out-Null
    if ([VibesBepMinFlow]::IsWindowVisible($h) -and $sb.ToString() -like "*BepInEx*") {
        [VibesBepMinFlow]::ShowWindow($h, $SW_MINIMIZE) | Out-Null
    }
    return $true
}
[VibesBepMinFlow]::EnumWindows($callback, [IntPtr]::Zero) | Out-Null
'''


def _minimize_bepinex_console() -> None:
    """Minimize the BepInEx console window if it's currently open.

    Confirmed 2026-09-02: this window spawns fresh on every relaunch at a
    fixed position (76,76)-(1444,852), which directly overlaps
    EYEBALL_REGION (75,100,125,150) below - if it happens to be on top of
    the real Armello window right when step_2 polls that region, the
    eyeball check never matches and the attempt times out. step_1's own
    SetForegroundWindow only raises the real "Armello" window above it,
    which isn't the same as this console never being visually on top at
    some later moment - minimizing it here removes the risk outright
    rather than relying on z-order staying put."""
    subprocess.run(["powershell.exe", "-Command", _MINIMIZE_BEPINEX_SCRIPT], capture_output=True, text=True)


def step_2_wait_for_main_menu(timeout_seconds: float = cfg.timing("step_timeout"), poll_seconds: float = cfg.timing("poll_seconds")) -> None:
    """Poll the eyeball-badge region until it matches the main-menu baseline,
    confirming we've actually reached the interactive main menu (not still on
    the intro cutscene/splash, which occupies the same window but doesn't
    show this icon there).

    Confirmed 2026-08-29: launch-to-main-menu took only a few seconds in
    practice, well inside this timeout - the slow part historically was a
    human clicking through manually, not the game itself.
    """
    set_status("Step 2: waiting for the main menu (checking eyeball icon)...")
    deadline = time.monotonic() + timeout_seconds
    while time.monotonic() < deadline:
        shot = screenshot(ARMELLO_SCREEN)
        crop = crop_region(shot, *EYEBALL_REGION)
        if images_equal(MAIN_MENU_BASELINE, crop, tolerance=EYEBALL_TOLERANCE):
            set_status("Step 2: main menu confirmed.")
            print("Main menu confirmed.")
            return
        time.sleep(poll_seconds)
    set_status("Step 2: TIMED OUT waiting for the main menu.")
    raise TimeoutError(f"Main menu not detected within {timeout_seconds}s (eyeball region never matched baseline)")


def _wait_then_click(seconds: float, x: int, y: int, label: str) -> None:
    """Shared helper for steps 3-8: pause, then click. Each step below
    already confirmed its own (x, y) live before being written here - see
    that step's own docstring for what the click does and why that spot."""
    set_status(f"Waiting {seconds}s, then clicking {label}...")
    time.sleep(seconds)
    set_status(f"Clicking {label} at ({x}, {y})")
    click(x, y, screen_number=ARMELLO_SCREEN)
    print(f"Clicked: {label} ({x}, {y})")


def step_3_open_singleplayer_menu() -> None:
    """Click "Singleplayer" to expand its submenu (Continue, Prologue, New
    Game, Custom Game).

    Confirmed 2026-08-29 at (3105, 755) - the small diamond icon just left
    of "Multiplayer" in the main menu list. Landing there while Singleplayer
    is collapsed expands it (confirmed by watching "Multiplayer" get a hover
    highlight in the same screenshot - the hit target is a bit taller than
    just the "Singleplayer" text line, extending down toward Multiplayer).
    """
    set_status("Step 3: opening the Singleplayer menu...")
    _wait_then_click(cfg.timing("wait_before_singleplayer"), *cfg.point("menu_singleplayer"), "Singleplayer")
    set_status("Step 3: Singleplayer menu opened.")


def step_4_click_new_game() -> None:
    """Click "New Game" in the expanded Singleplayer submenu.

    Confirmed 2026-08-29 at (3200, 975) - opens a confirmation dialog
    ("Starting a new Singleplayer game will clear your last saved session.
    Do you wish to continue?").
    """
    set_status("Step 4: clicking New Game...")
    _wait_then_click(cfg.timing("wait_before_new_game"), *cfg.point("menu_new_game"), "New Game")
    set_status("Step 4: New Game clicked (confirmation dialog should be open).")


def step_5_confirm_new_game() -> None:
    """Click OK on the "this clears your last saved session" dialog.

    Confirmed 2026-08-29 at (2300, 1500) - the OK button (Cancel sits to its
    left on the same dialog; don't confuse the two if this ever needs
    re-calibrating). Advances to the Select Hero screen.
    """
    set_status("Step 5: confirming New Game (OK)...")
    _wait_then_click(cfg.timing("wait_before_new_game_ok"), *cfg.point("menu_new_game_ok"), "OK")
    set_status("Step 5: confirmed - Select Hero screen should be open.")


def step_6_select_hero_amber() -> None:
    """Pick Amber the Far Seeker from the hero portrait grid.

    Confirmed 2026-08-29 at (1700, 800) - top-right portrait in the 2x4
    grid. Chosen for highest Wits (5 of the 8 heroes shown), which makes
    drawing cards easier, per Sean.
    """
    set_status("Step 6: selecting hero (Amber)...")
    _wait_then_click(cfg.timing("wait_before_hero_pick"), *cfg.point("menu_hero_amber"), "Amber portrait")
    set_status("Step 6: Amber selected.")


def step_7_confirm_hero_select() -> None:
    """Click "Select" to lock in the chosen hero.

    Confirmed 2026-08-29 at (3500, 2100) - bottom-right corner button.
    Advances to the Finalise screen (all 4 players shown with Ready checks).
    """
    set_status("Step 7: confirming hero selection...")
    _wait_then_click(cfg.timing("wait_before_hero_select"), *cfg.point("menu_hero_select"), "Select")
    set_status("Step 7: hero selection confirmed - Finalise screen should be open.")


def step_8_ready_up() -> None:
    """Click "Ready" on the Finalise screen to start the match.

    Confirmed 2026-08-29 at (3500, 2100) - same coordinates as step 7's
    Select button, since Ready sits in the same bottom-right corner slot on
    the next screen (not because it's literally the same click). Leads into
    a loading/transition screen showing all 4 hero models posed together.
    """
    set_status("Step 8: readying up...")
    _wait_then_click(cfg.timing("wait_before_ready"), *cfg.point("menu_ready"), "Ready")
    set_status("Step 8: readied up - match should be loading.")


def step_9_wait_for_choose_a_quest(timeout_seconds: float = cfg.timing("step_timeout"), poll_seconds: float = cfg.timing("poll_seconds")) -> None:
    """Poll the "CHOOSE A QUEST" banner region until it matches baseline,
    confirming the match has finished loading and the first in-game screen
    (quest choice) is actually up - same technique as step_2's eyeball check.

    Confirmed 2026-08-29: this screen follows step 8's "Ready" click once
    the match finishes loading (the "Reticulating Splines" loading screen in
    between doesn't show this banner at all, so no false-positive risk there).
    """
    set_status("Step 9: waiting for Choose a Quest screen...")
    deadline = time.monotonic() + timeout_seconds
    while time.monotonic() < deadline:
        shot = screenshot(ARMELLO_SCREEN)
        crop = crop_region(shot, *QUEST_BANNER_REGION)
        if images_equal(QUEST_BANNER_BASELINE, crop, tolerance=QUEST_BANNER_TOLERANCE):
            set_status("Step 9: Choose a Quest screen confirmed.")
            print("Choose a Quest screen confirmed.")
            return
        time.sleep(poll_seconds)
    set_status("Step 9: TIMED OUT waiting for Choose a Quest screen.")
    raise TimeoutError(f"Choose a Quest screen not detected within {timeout_seconds}s")


def step_10_pick_quest() -> None:
    """Click the middle quest card ("Scenic Route" in the run this was
    confirmed against - the specific quest offered is randomized, this
    always picks whichever quest lands in the middle slot).

    Confirmed 2026-08-29 at (1900, 1500).
    """
    set_status("Step 10: picking a quest...")
    _wait_then_click(cfg.timing("wait_before_quest_pick"), *cfg.point("menu_quest_middle"), "middle quest card")
    set_status("Step 10: quest picked.")


def step_11_wait_for_end_turn_banner(timeout_seconds: float = cfg.timing("step_timeout"), poll_seconds: float = cfg.timing("poll_seconds")) -> None:
    """Poll the END TURN button region until it matches baseline, confirming
    the board has fully loaded. This is the last checkpoint in the whole
    flow - once it matches, wait 5 more seconds (per Sean: the END TURN
    banner appearing doesn't mean the game is fully settled yet - a few
    things still finish happening after it shows up), then we're ready.

    Confirmed 2026-08-29 at region (3550, 1900, 3700, 1915), overlapping the
    "END TURN" text itself; widened and given a night-time baseline too on
    2026-09-02 - see END_TURN_REGION/END_TURN_BASELINES' own comment.
    """
    set_status("Step 11: waiting for END TURN banner (board fully loaded)...")
    deadline = time.monotonic() + timeout_seconds
    while time.monotonic() < deadline:
        shot = screenshot(ARMELLO_SCREEN)
        crop = crop_region(shot, *END_TURN_REGION)
        if any(images_equal(b, crop, tolerance=END_TURN_TOLERANCE) for b in END_TURN_BASELINES):
            set_status("Step 11: END TURN banner seen, settling for 5s...")
            time.sleep(cfg.timing("settle_after_board_ready"))
            set_status("Step 11: ready! Launch flow complete.")
            print("Ready! Launch flow complete.")
            return
        time.sleep(poll_seconds)
    set_status("Step 11: TIMED OUT waiting for END TURN banner.")
    raise TimeoutError(f"END TURN banner not detected within {timeout_seconds}s")


def _kill_and_relaunch_armello() -> None:
    """Force-kill Armello (if running) and relaunch it fresh via the Steam
    URI - the same cold-start cycle used for every full-flow test. Uses
    subprocess directly rather than a desktop_automation primitive since
    this is Armello-specific process management, not general desktop control."""
    subprocess.run(["powershell.exe", "-Command", "Stop-Process -Name armello -Force -ErrorAction SilentlyContinue"])
    time.sleep(cfg.timing("wait_after_kill"))
    subprocess.run(["powershell.exe", "-Command", f"Start-Process 'steam://rungameid/{ARMELLO_STEAM_APPID}'"])


def run_full_flow(max_attempts: int = MAX_ATTEMPTS, overall_timeout_seconds: float = FULL_FLOW_TIMEOUT_SECONDS) -> None:
    """Run the complete launch-to-ready flow (steps 1-11), from a cold kill
    + relaunch through to the END TURN banner confirming the board's ready.

    If a full attempt doesn't reach the END TURN banner within
    overall_timeout_seconds, it's considered failed - whichever step was
    running raises its own TimeoutError naming what it was waiting for, so
    the failure is logged with exactly where it got stuck, not just "it
    didn't work." That attempt is abandoned and retried from a fresh cold
    kill + relaunch (not resumed) up to max_attempts times, since a stuck
    step usually means the game's state is already wrong in some way a
    resume wouldn't fix.

    Each step that supports it gets whatever time remains before the
    overall deadline, not a fresh full timeout of its own - otherwise step 1
    and step 2 alone could each claim 60s and blow the 120s budget before
    step 9 or 11 ever got a chance to time out on their own terms.

    Saves whichever window/cursor position was active before this call and
    restores both when it's done (success OR failure) - added 2026-09-03
    (Sean: "if im typing on another screen... i cant really multitask") so
    a launch running in the background doesn't leave focus/the mouse
    stranded on Armello afterward. Captured once, outside the retry loop -
    not per attempt, since the user's own context doesn't change between
    our own automated attempts.
    """
    overlay_owner = status_overlay.ensure_running()  # show what we are doing; closes itself when we are done
    user_ctx = save_user_context()
    try:
        last_error: Exception | None = None
        for attempt in range(1, max_attempts + 1):
            set_status(f"Attempt {attempt}/{max_attempts}: killing and relaunching Armello...")
            print(f"--- Attempt {attempt}/{max_attempts} ---")
            _kill_and_relaunch_armello()
            deadline = time.monotonic() + overall_timeout_seconds

            def remaining() -> float:
                return max(1.0, deadline - time.monotonic())

            try:
                step_1_focus_armello_window(timeout_seconds=remaining())
                step_2_wait_for_main_menu(timeout_seconds=remaining())
                step_3_open_singleplayer_menu()
                step_4_click_new_game()
                step_5_confirm_new_game()
                step_6_select_hero_amber()
                step_7_confirm_hero_select()
                step_8_ready_up()
                step_9_wait_for_choose_a_quest(timeout_seconds=remaining())
                step_10_pick_quest()
                step_11_wait_for_end_turn_banner(timeout_seconds=remaining())
                print(f"Full flow succeeded on attempt {attempt}/{max_attempts}.")
                return
            except Exception as e:
                last_error = e
                set_status(f"Attempt {attempt}/{max_attempts} FAILED: {e}")
                print(f"Attempt {attempt}/{max_attempts} failed: {e}")

        set_status(f"Full flow FAILED after {max_attempts} attempts. Last error: {last_error}")
        raise RuntimeError(f"Full flow failed after {max_attempts} attempts. Last error: {last_error}")
    finally:
        restore_user_context(user_ctx)
        if overlay_owner:
            time.sleep(cfg.timing("overlay_linger"))
            status_overlay.stop()


if __name__ == "__main__":
    run_full_flow()
