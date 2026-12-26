# Armello Card Art — Prompt Guidelines

Reusable rules for writing image-generation prompts for new card art. Apply these to every card prompt from here on.

## Composition
- **Aspect ratio: 2:1 landscape.** Matches the real frame size we found in the game's texture grid (1024x512 per animation frame).
- **Focal point / subject in the right ~60-65% of the frame.** The game's UI overlay (rules text, cost icon, "Play to X" banner) covers roughly the left third to left-half of the card art at runtime — confirmed by screenshot of "Claudes Card" in-game. Anything critical to the composition placed there gets partially obscured.
- **Left third = secondary/atmospheric only.** Fog, foliage, blurred background, negative space — nothing the eye needs to resolve clearly.
- **No card frame, border, vignette, or text baked into the image.** The game supplies its own frame/parchment overlay; a generator-added border fights with it.

## Style
- Painterly digital fantasy illustration, semi-realistic rendering, soft rim lighting.
- Muted/desaturated earthy palette (deep greens, browns, near-blacks) with ONE warm or saturated accent color at the focal point.
- Moody, atmospheric lighting — dramatic depth of field.
- Reference: Mountain Moss (CON08) real card art — mossy hollow log, forest, teal-green light shafts.

## Characters
- **Armello has no humans — every character is anthropomorphic animal-folk.** Never write a bare "figure," "warrior," "hand," or "arm" in a prompt; a generator defaults those to human anatomy. Always qualify: "anthropomorphic animal-folk figure," "clawed paw," "armored, clawed forearm," etc. Applies even to partial/cropped shots (a gauntleted arm, a reaching hand) where the species wouldn't otherwise be specified anywhere else in the prompt.

## Known issue to fix
"Heart of the Old Oak" (first custom card, already built and deployed) was composed centered, not right-weighted — the glowing log focal point sits in the middle and is partially covered by the text overlay in-game. Candidate for a re-generation pass once the composition rule above is locked in.
