# The rig

A set of Python scripts that **drives Armello on a Windows desktop from WSL**:
take screenshots, click, wait for screens to appear, launch a match, stack the
deck, find a card in hand, capture card images. Nothing in Oakfall *needs* it.
The mod, the installer and the cards all work without it. It exists so an AI
agent (or you) can load a match and look at things without clicking through the
menus by hand.

**The mechanics are all here, but they are tuned to one computer.** Every click
point, screen region, baseline image and delay lives in `rig.config.json`, and
the numbers in `rig.config.example.json` are the maintainer's. On your machine
you measure your own values once (see *Set it up*). Until you do, the scripts
will click the wrong places.

It is a convenience, not a guarantee. The clicks are blind (nothing checks that
a click landed), so a wrong measurement shows up as a timeout or a stuck menu,
not an error. It is not meant to be 100% robust on every setup.

## What it's for

Two uses, and almost every script serves both:

- **Away mode (load a match while you're not at the computer).** The agent
  launches Armello, clicks through the menus, stacks the deck, waits for the
  board, and has a match ready, optionally with a particular card in hand, so you
  come back to a game that is already loaded instead of a main menu.
- **Dev mode (things the agent can do for itself while working).** Look at the
  screen, check what a card looks like in game, capture screenshots, verify art,
  cycle turns, grant a Follower, and so on.

| Script | What it does | Away mode | Dev mode |
|---|---|:-:|:-:|
| `armello_test_flow.py` | Kill and relaunch Armello, click through to a ready match (Amber, first quest) | yes | yes |
| `load_armello_with_card.py` | Keep relaunching until a named card is in hand | yes | |
| `stack_deck.py` | Set one card's deck count so it's drawn often (game must be closed) | yes | yes |
| `cycle_turn.py` | End the turn and fast-forward to the next one | yes | yes |
| `open_inventory.py` | Open the hero inventory | yes | yes |
| `find_card_in_hand.py`, `find_follower_in_party.py` | Zoom a card and match it by its art | yes | yes |
| `vanity_check.py` | Capture all 45 card images in one long run | yes (long) | |
| `grant_followers.py`, `set_stat.py` | Give Followers / set a stat (needs a special plugin build, see below) | | yes |
| `desktop_automation.py` | Screenshot, click, keys, window focus, crop, compare | | yes |
| `check_armello_window.py` | Check the game window is where the config expects | yes | yes |
| `status_overlay.py` | On-screen text of what the rig is doing | yes | yes |
| `overlay_ruler.py`, `overlay_confirm_target.py` | Show a pixel ruler / outline regions, for measuring | | yes |
| `apply_card_mask.py`, `derive_*mask*.py` | Cut the game background off card screenshots (no game needed) | | yes |
| `find_art_offset.py`, `verify_art_credit.py` | Match live art / the credit tooltip against references | | yes |
| `build_*texture*.py`, `build_atlas_sheet.py` | Build card art sheets (no game needed) | | yes |
| `build_card_check_data.py` | Build the website's card data (needs `VIBES_DIR`) | | yes |

### Plugin build for granting Followers

A plain `DEV` build leaves the Follower hook switched off, and `grant_followers.py` then fails with an
unconsumed trigger file. Build with
`-p:DefineConstants=DEV%3BSTATSET_ONLY%3BWITH_FOLLOWERS -o <temp folder>`, copy the DLL into the game's
`BepInEx/plugins`, and put the release DLL back when you're done.

## Set it up on your computer

You need Windows with WSL, Python 3 with `numpy`, `Pillow` and `opencv-python`,
and the game installed.

1. `ARMELLO_PATH` is the folder containing `armello.exe` (for the tool and
   `stack_deck.py`). `VIBES_DIR` is only for the website-data scripts.
2. `cp rig.config.example.json rig.config.json`. Your copy is git-ignored.
3. Work through the steps below. You are replacing every number in the config
   with your own, one screen at a time, until the whole match loads.

### Measuring: the ruler and the banner

- **Ruler.** `python3 overlay_ruler.py` draws a pixel ruler over your screen so
  you can read off coordinates by eye. `python3 overlay_ruler.py stop` removes
  it. Take a screenshot of the game (`desktop_automation.screenshot(N)`) and read
  the point against the ruler.
- **Check a region.** `python3 overlay_confirm_target.py x1 y1 x2 y2` outlines a
  rectangle on screen, so you can see whether your numbers land where you meant.
  `... stop` removes it.
- **Status banner.** While a script runs, a banner at the top of the screen shows
  what it's doing ("Waiting 3s, then clicking Select...", "Waiting for the main
  menu..."). It closes by itself when a match is ready or when Armello closes.
  `python3 status_overlay.py start` / `stop` shows or hides it by hand;
  `"status_overlay": {"enabled": false}` in the config turns it off. An agent
  can show or hide the ruler and the banner any time you ask.

### Step by step

Do these in order. Run each step, watch the banner, fix the numbers, and move on
only when it works.

1. **Find your screen number.** It is the Windows display index (0 is your first
   monitor). List them with
   `powershell.exe -Command "Add-Type -AssemblyName System.Windows.Forms; [System.Windows.Forms.Screen]::AllScreens | % { $_.DeviceName + ' ' + $_.Bounds }"`.
   Put it in `screen_number`. Run `python3 check_armello_window.py` with the game
   open: the window must sit flush with that screen's top-left corner.
2. **Check the basics.** A screenshot of that screen
   (`from desktop_automation import screenshot; screenshot(N)`) should show the game. The temp folder is found automatically (set
   `temp_dir_windows` only if that fails).
3. **Capture the baseline images.** A baseline is a small crop of the screen that
   proves "we are on screen X". With the game on each screen, measure the region
   with the ruler, then save the crop into `baselines/`:
   `main_menu` (a small icon that only exists on the main menu), `quest_banner`
   ("Choose a Quest"), `end_turn` (the End Turn button, once in daylight and once
   at night), `fast_forward`. In Python:
   `from desktop_automation import screenshot, crop_region; crop_region(screenshot(N), x1, y1, x2, y2)`
   returns a file you can copy into `baselines/`. Update the matching entries in
   `regions` and `baselines`.
4. **Walk the menu, one click at a time.** `armello_test_flow.py` has one function
   per step (`step_1_focus_armello_window` ... `step_11_wait_for_end_turn_banner`).
   Open the game at the main menu and run them from a Python prompt one at a time:
   `import armello_test_flow as f; f.step_3_open_singleplayer_menu()`. Each click
   point is in `points` (`menu_singleplayer`, `menu_new_game`, ...). If it clicks
   the wrong place, measure that point with the ruler, fix the number, run again.
   Do the next step only when this one lands.
5. **Tune the waits.** `timings` holds every delay and timeout. A slow computer
   needs longer `wait_before_*` values and bigger timeouts. If a step clicks before
   the screen is ready, raise its wait.
6. **Run the whole thing.** `python3 armello_test_flow.py` should now go from a cold
   start to a ready board by itself, with the banner narrating. If an attempt times
   out it relaunches and tries again (`full_flow_attempts`).
7. **The extras, same way.** Hand slots (`hand`), the inventory button, the
   Follower slots, and the card regions (`card_view`, `card_art`) are measured and
   checked exactly like the menu clicks. Do them when you need those scripts.

### Things that will bite you

- A different monitor size or aspect ratio moves everything. Re-measure all of it.
- Windows display scaling must be consistent between measuring and running.
- The End Turn baseline has a day and a night version; the fast-forward baseline
  must match pixel for pixel, so re-capture it on your machine.
- The art-matching scripts compare at a fixed pixel scale and only work at the
  resolution they were measured at.
- Importing some modules starts a hidden status banner. Stop it with
  `python3 status_overlay.py stop` if it lingers.
