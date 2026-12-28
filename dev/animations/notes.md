# Animation notes

Lessons and rules from making the 45 card animations (Sean-approved). The old
per-version file names (`05_v5_softer_desync` and so on) are gone: every card
now lives in `cards/<card name>/` and is rebuilt from its `recipe.json` with
`python render.py 24 --install` (the game plays 24 frames per card). Where
this file mentions `cards-x/`, `work/` or numbered versions, that is how the
work was done at the time.

# cards-x runbook — procedural card animation (read this first in a new session)

**Rules:** work ONLY inside `armello/cards-x/` (never `cards/`, never game files — another Claude owns the mod). One folder per card (`<card name>/`, contains `00_original.jpg`); results numbered sequentially `NN_<tag>.gif/.mp4`; scratch in `<card>/work/`.

## Target spec (from the other Claude)
32 frames, 24 fps -> 1.33s loop. Game sheet = 4096x4096, 4 cols x 8 rows of 1024x512 frames, row-major. We render 1024x512 frames (`fx.py` W,H,N,FPS).

## What failed (don't retry)
OpenAI GIF output (`anim.py`, only `gpt-image-2.6-sunburst/flare` accept it, max 16 frames, 960x480 at 16): the model repaints the whole frame each step (avg frame diff 9-14/255) -> shimmer/jiggle; prompts can't stop it; registering out the global drift (`stabilize.py`) didn't help. Sean: "that animation is baaaad". Dead end.

## What works (Sean: Fennick `04_proc_a_light` "looks quite passable")
Procedural effects on the ORIGINAL pixels: zero flicker, exact loops. `fx.py` has: light/bloom breathing, shafts, dust motes, depth parallax sway (`depth.py` -> Depth-Anything-V2-Small, run with CUDA_VISIBLE_DEVICES=0; domo uses GPU1), fog. Rules learned:
- Everything is integer-cycle sines of theta=2*pi*t/32 -> perfect loop. Check: seam (frame0 vs last) should be <= a normal frame step.
- 1.33s is too short for drifting things (they'd cross the frame): OSCILLATE in place instead (orbiting motes, swaying fog phase).
- Fog must be FAINT (`--fog 0.022`; 0.07 looked like smoke blotches). Light-only is the quietest; Sean liked it.
- Sean wants "ultra minimal, slow, not super noticeable but DOES animate".

## Batch plan (Sean says "go"; he's away, tokens are limited)
1. Build the missing effect library into fx.py (each = integer-cycle, masked by color/brightness/depth): specular glint sweep (metal/gems), ember/fire flicker, liquid shimmer/caustics (potions), aura/rune pulse (color-keyed), masked displacement sway (foliage/cloth), candle-style light flicker. Keep parallax as the shared base.
2. For each of the 46 cards: view the original ONCE at reduced size (<=512px wide), choose 2-3 effects that fit what's IN the card so cards don't feel repetitive (circlet -> glint; potion -> liquid shimmer; brand -> embers...). Write the per-card choice to `cards-x/PLAN.md` (one line each) and the exact fx.py command into `<card>/work/cmd.txt`.
3. Render. Verify with NUMBERS first (seam <= step, mean-brightness drift, avg step roughly 0.3-3, no >10% washout), and at most ONE small contact sheet per card — don't view every frame/variant (image tokens are the budget).
4. If tokens remain after all 46: second pass with a variation per card (different effect mix / strength), saved as the next numbers, never overwriting.
5. Final report: table of card -> effects -> file names. Sean reviews the GIFs himself (open the .mp4 if the GIF bands). The 4x8 game sheet is not built yet; do it only when Sean asks (frames are in `<card>/work/frames_<tag>/`).

## Update after batch 1 (10 cards done, see PLAN.md)
- Use `fx2.py` (superset of fx.py): adds `--aura` (color-keyed breathing glow, hue 0-179 OpenCV, NO hue wraparound: peach/pink petals are hue 0-14 not 150-179), `--glint`, `--ripples`, `--motecolor/--moteroi`, `--fogwhere/--fogcolor`. It prints QC numbers and writes `<card>/work/qc_<tag>.png` (frames 0/11/22 + x5 motion map).
- Run `depth.py "<card>"` (CUDA_VISIBLE_DEVICES=0) once per card before using --parallax.
- Parallax is the loudest layer on busy scenes (swims every edge). Default it to 2-2.5px; the glow/ripple/glint effects carry the animation.
- Cheap QC: stack `qc_*.png` columns 2 (frame 11) + 4 (motion map) for 3 cards per image. Check glow lands where intended, nothing blown out.
- Color-key aura by testing mask coverage/centroid numerically first (see how dawnpetal was fixed) before eyeballing.
- Still not human-verified on motion. Ask Sean which of the batch-1 cards read well before scaling to the rest.

## STANDING RULE (Sean, 2026-11-27): NEVER use --parallax. "The camera rotations are always bad" — skip 100% of the time.
Use glow/aura, shafts (--shaftflip mirrors them for light from the right), glint, ripples, motes, faint fog only. Batch-1's `*_calm` files still contain 2-2.5px parallax — offer no-parallax redos. Go alphabetically; barkward is done (01-03, favorite 03_v3_combo).

## STANDING RULE #2 (Sean, 2026-11-27): NO whole-card pulsating/wobbling fog
The `--fog` effect (in-place swaying haze patches, esp. `--fogwhere all`) reads as "fog pulsating in and out across the whole card" and Sean rejected it ("that particular way of using that effect is no good"). Do not use --fog at all unless a genuinely different, localized form is built and approved. Also use `--slow` by default (Sean asked for slower motes/light on barkward).
Also learned: a QC pass of "no washout" does NOT catch a near-static render — avgstep is whole-card so it is tiny for localized effects (fine!). Use the pixel-range test instead: share of pixels whose max-min over the loop exceeds 10 levels should be >~2-3% with a peak >~60/255 (blightbrand v3 = 3.9% / 66; spores-only = 0.9% is too sparse). The blightbrand first pass was a true failure (0.01 avgstep AND ~0 pixels changing: green key too small, glint box missed the blade). Measure mask coverage/centroid numerically before rendering.

## fx2.py additions (bramble mail, 2026-11-27)
- `--glintkey H0,H1,Smin,Vmin` restricts the glint to a hue family (e.g. thorns 12,40,70,90) so it never lights up bright sky/background; without it the glint sweeps any bright pixel in its box (showed as a hard-edged lit rectangle).
- Tiny glow sources (slits, eyes) need aura gain ~2-3 (not 0.3-1) to reach the ~3-5% pixel-change bar.

## DEFAULT CALM SETTINGS (Sean-approved on circlet/bramble, 2026-11-27) — start every card from these
`--slow --desync --pulse 0.08 --shaftmod 0.2 --twinkle 0.35` ; aura gain: judge vs the ORIGINAL (compare a crop side by side) — the original's own glow is usually the right ceiling (circlet: 0.4 was right, 1.2 washed out the moss). Sean's feedback so far: "pulsing too much" (fixed by pulse/shaftmod/twinkle), "glow too intense". Aura keys can be box-limited: `--aura H0,H1,Smin,Vmin,gain,flicker,x0,y0,x1,y1`.
Winners so far are listed in PLAN.md.

## Sporadic glow (Sean: "the pulse is hard to defeat... make it sporadic so you can't notice the loop")
Sine pulses always read as a loop and Sean rejects them even when tiny. Use `--sporadic AMP --spmin K --spmax K`: per-glow-cluster random periodic signal (harmonics spmin..spmax), dim baseline with brief flares. SLOWER = lower harmonics (Sean picked spmin 1, spmax 2 = "extra slow" on creedspeaker; fast 4-10 is too crackly). Pair with `--desync`. Tinted glow: aura params 11-13 = r,g,b (e.g. red `1.0,0.10,0.06`) when the source runes are too dim to glow their own color. Aura hue ranges can wrap (e.g. 165,10 = red). Unfair-comparison trap: never diff a render against a plain resize of the original (the renderer cover-crops to 2:1) — compare over TIME inside the render instead.

## NEVER #3 (Sean, 2026-11-27): no displacement/warp effects at all (--sway, --ripples-style warping of existing pixels)
Tried a masked smoke-curl warp on creeping malaise (tight waves = "on LSD"; long slow waves = still "just ends up looking like warping"). Sean: "that effect class seems to just end up looking like warping". Do NOT use `--sway` (or any pixel-displacement effect) on anything. (`--ripples` on mirefall/fingers-of-the-mire is the same class — ask Sean before using it.) Smoke/steam: leave still, or use ADDED soft particles instead of warping the painted smoke.
Never list so far: parallax/camera sway, whole-card pulsating fog, any warp/sway displacement.

## --selfmod (found on dawnpetal, 2026-11-27)
Aura also brightens/dims the keyed pixels THEMSELVES by `--selfmod` (default 0.12) x (mod-1), independent of glow gain. For "barely perceptible" glows, lower BOTH: e.g. gain 0.04 + `--selfmod 0.02` (Sean approved this on dawnpetal). Pollen/motes contribute ~0 to brightness swing; judge swing with the flower-area mean brightness over the loop.

## Thin-line glows + spdecay (fallen oak aegis, 2026-11-27)
Thin glowing LINES (cracks, veins) need high glow gain (~4) AND high `--selfmod` (~0.3) to be visible at all — at gain 0.8/selfmod 0.06 they changed 0.02% of pixels. Then soften for Sean's taste (gain 2.5, selfmod 0.18, `--sporadic 0.4`). `--spdecay 1.5` makes low harmonics dominate = smoother, lazier swells (Sean: "soften it and slow it"). Per-aura sporadic range: aura params 14,15 (tint 10-12 = -1,-1,-1 for none).

## PARTICLES: use sparingly (Sean, 2026-11-27)
Sean picked lantern-of-the-old-roads v3 (flicker only) and explained: the firefly idea looked good but the motes looked "a bit robotic/repetitive" — "skip the particles entirely so we can limit the use of that effect." Default to NO motes. Only add particles when a card really calls for them (e.g. embers off a fire), and keep counts low. Prefer glow/glint/shaft effects. (Earlier approved cards that already include particles stay as approved.)

## NEVER #4 (Sean, 2026-11-27/28): grass/foliage sway (shear warp) also rejected — "that warping effect looks like you're on LSD"
Even confined to the grass outline, horizontal-only, tips-bend-more shear (`--sway ... --swayheight --swayyw 0`) reads as warping. Do not use `--sway` ever again. For sunny/outdoor cards use sun glow in the sky (aura on bright sky), shafts, and a very soft whole-card luster band (`--glint g,0,0,1,1 --glintluma 0 --glintwidth 5`, gain 0.025-0.04; 0.10 flashed the whole card).

## Marcher's Ration lessons (2026-11-28) — a painful card
Rejected on a sunny, nothing-glows daylight scene: pulsing flowers ("too cheap"), whole-card luster band, grass sway ("LSD"), strap/buckle glint ("way too targeted"), rays. What survived: a drifting cloud-wisp layer confined to the small sky strip (`--skyclouds amp,period,x0,y0,x1,y1 --skytint r,g,b --skyhalf --skyfrac f`): traveling waves + crossfade so it loops exactly; slower drift = smaller `--skyfrac`. LESSON: for bright daylight cards with nothing glowing, do not stack effects — try ONE atmospheric thing in a small area, ask early, and move on; Sean tires of long iteration ("several eternities").

## Star twinkle recipe (roots remember, 2026-11-28 — Sean: "pretty rad", but must be toned WAY down)
`--stars gain,x0,y0,x1,y1 --starsm S`: finds stars as small bright points (top-hat) on DARK surroundings only (blurred-luma < 0.4; without that rule it grabs cloud edges and flashes/darkens them), each star gets its own fast random flicker. Defaults too strong (gain 0.3, starsm 0.8 -> 9.7% of sky pixels changing). Use ~gain 0.1 starsm 0.3 or less. Works on any night card with stars.

## Session 2 additions (all 45 cards finished 2026-11-28) — see FINAL.md for the approved file per card
New scripts (all overlay on an existing `work/frames_<tag>/` set, exact loops, never warp painted pixels):
- `flash.py` storm-flash overlay (amp ~0.035 is already plenty); `sparkle.py` 4-point star glints (--coin/--extra/--scatter/--bokeh/--rays);
  `wind.py` (--gust brightness gusts, --leaves blown leaves, --wisps thin horizontal ground/sky wisps, --wispexcl polygon fence);
  `lightpass.py` (light pass-over instead of pulsing: dim+bright static renders blended by a travelling band);
  `flame.py` (additive blue/purple flame tongues + sparks); `orbit.py`/`storm.py` (leaves orbiting a tornado on fitted ellipse rings, CCW).
fx2.py: `--moteorbit` (smaller = slower), `--motesize`, `--moteexcl x0,y0,x1,y1` (keep particles out of a box), `--starharm`, per-aura param 16 (1 = one unified glow, no per-cluster phases) and 17 (per-aura selfmod); env `FX_ORIG=<file>` renders from an alternate still (stonesinger no-antler, made with an OpenAI masked edit, patch-only).
Lessons: Sean always wants things calmer (default glows low, sporadic 0.2-0.3); "pulse" = rejected, "light passing over" = liked; whole-card flashes must be tiny; sky/cloud motion and any warp look terrible; particles OK when slow, big, and kept off faces; he judges motion himself, so numbers + one frame check then ask.

## Animated WebP: rectangle artifacts (Brother Fennick, 2026-12-27)
Faint rectangles in the middle of an animated card came from WebP encoding, not from the frames. By default the
encoder stores most frames as a changed rectangle pasted over the last one, and with lossy compression its edges
show. Fix: store whole frames (`kmin=1, kmax=1`) or save lossless (`lossless=True`). Raising quality alone does
not stop the patching. Sean approved lossless at 960 px for Fennick's website image (about 5 MB).
All three image scripts (`build_animated_cards.py`, `build_effected.py`, `build_site_images.py`) now save
animations lossless. The captures rebuilt this way average about 8 MB a card.

## Motes (orbiting specks): use sparingly (2026-12-27)
The same circling specks on card after card read as one repeated effect. They are now only on Heart of the Old Oak,
Wayfinder's Bark-Map, Whispers of the Worm and Creedspeaker. Don't add `--motes` to another card without a reason.
