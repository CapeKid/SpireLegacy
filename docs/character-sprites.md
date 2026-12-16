# Original class sprites

CapeKid's Spire Legacy 1.0.10 includes three original RGBA atlases under the mod's MIT license:

- `heir/characters/knight.png`: silver armor, crown, green scarf, sword and shield.
- `heir/characters/mage.png`: blue hood, violet robe, crystal staff and cyan magic.
- `heir/characters/ranger.png`: green hood, leather clothing, bow and quiver.

Created with the built-in OpenAI imagegen tool in reference/edit mode. The mod's original selection icon supplied style for Knight; the original Knight atlas supplied consistency references for Mage and Ranger. No extracted game artwork was used in or distributed with these assets.

Each 1448×1086 atlas has twelve authored poses. Row one contains four idle frames; row two contains four class attack frames; row three contains skill, hurt, defeated and victorious poses. Sprite regions, foot anchors and hashes are recorded in `sheets/character_art.json`. Runtime foot alignment keeps the character grounded. Mage's spell-release region extends 30 pixels into the neighboring empty gutter; the recovery frame excludes that gutter. Preflight checks meaningful alpha remains inside every region. A canvas shader discards faint alpha below 0.06 to prevent near-transparent generation residue from showing in adjacent frames.

Idle and attack are frame animations. Skill and hurt hold an authored pose briefly and return to idle; death and victory hold their authored poses. Native animation triggers and card-play hooks select these states without delaying gameplay. Rest sites and merchants use the selected class's idle animation. Trait sizes/colors remain supported. Family colors appear on the banner rather than tinting the entire illustration.

## Class-size comparison and Workshop captures

All three classes normalize their authored sprite height to 230 local units before trait and scene scaling. Dwarfism multiplies this by 0.8 (184 units), while Gigantism multiplies it by 1.3. Class identity does not add a size multiplier. The initial Workshop gallery compared Dwarfism Knight/Ranger heirs with a normal-sized Mage, making the Mage appear larger. The replacement combat captures use no traits, no manor investment, Ascension 0, the same seed and viewport, and an idle pose. They are isolated visual fixtures, not natural campaign or balance evidence.

`scripts/sts2-class-size-check.py` verifies the loaded release DLL and class/trait state, checks native sprite scales and visible idle-art bounds for all three classes both without traits and with Dwarfism, then captures the three neutral combat images. It requires an already launched disposable owned-game oracle profile. This corrects the gallery comparison without changing intended trait effects or class artwork.

## Art direction and records

The original class atlases use compact fantasy proportions, clear silhouettes, dark contours and class-specific equipment. Original generation prompts and correction records have been removed from the current tree. These descriptions summarize the current art direction.

## 1.0.12 Mage death animation

`heir/characters/mage-death.png` is original built-in imagegen artwork, generated from the original mod Mage atlas as identity/style reference and then edited for slicing gutters. No game artwork is referenced or distributed. Four frames play at 5 FPS: fatal stagger, kneeling collapse, falling forward and settled defeat. Separate size normalization and ground anchors preserve the combat sprite scale; the final frame persists. Knight and Ranger retain their existing defeat poses. Rest-site sprites are twice their previous size; shop sprites are 1.75 times their previous size.

Generation prompt:

> Generate an original 4-frame DEATH ANIMATION sprite sheet for the exact Mage character in the reference, for Spire Legacy. Reference image is original mod artwork and character identity/style reference, not an edit target. Use same blue-purple hood, tiny golden crown, violet robe with golden trim, teal scarf, brown gloves/boots, wooden staff with cyan crystal. Clean bold cartoon outlines and cel shading, compact chibi proportions. Four equal square cells arranged 2 columns by 2 rows, transparent RGBA canvas. Each frame entirely inside its own cell with at least 15% transparent gutters on every side, no overlap. Reading order: frame 1 standing facing right, fatal stagger eyes closed, shoulders dropping, staff slipping; frame 2 collapsing onto knees, head bowed, staff tipping to right; frame 3 tipping forward toward ground, torso low, hands reaching floor, dropped staff nearby; frame 4 lying fully defeated face down, closed eyes, hood/cape settled, crystal staff resting horizontally beside body, consistent with reference fallen pose. Smooth consecutive collapse, SAME character anatomy/outfit/scale in all four frames. Ground baseline at cell-relative y=80%, all frames grounded, no scenery, no shadows or magic attack bursts, no gore, no text, labels or dividers. Crisp transparent original game sprites. Save as new mage-death atlas.

Production edit prompt:

> EDIT this Mage death atlas for production sprite slicing. Preserve the exact same original Mage identity, four consecutive collapse poses and reading order, 2 columns by 2 rows of equal square cells, cartoon outlines and transparent RGBA. SHRINK each entire frame including staff, cape and crown to 60% of its current size, centered horizontally in its own cell. Keep each frame's lowest ground-contact pixel at identical cell-relative y=80%. Leave at least 16% of each cell width fully empty on ALL sides of EVERY sprite; no pixels touching or crossing any cell boundary, including horizontal staffs in the bottom row. Ensure generous transparent empty gutters separate all 4 frames. Standing frame1, kneelingframe2, forward-fallingframe3, settled face-downframe4. Do not enlarge artwork to fill the canvas. No text, labels, gridlines, backgrounds, floor shadows or special effects. Exact square overallcanvas, clean transparency.

## Heir frame strips

Knight, Mage, and Ranger each have grounded strips for idle, attack, cast, hurt, death, and victory. Knight makes sword contact at full extension on the fourth attack frame. Mage and Ranger release a bolt or arrow on the third frame and land the hit after its short flight. The fixed foot anchor lets the existing facing, trait scale, tint, motion and hitbox logic apply to each sprite.

`sheets/character_anim.json` records the frame timing, foot anchors, source, and SHA-256 hashes. The original poses and the redraws for #251 use the mod's own costumes as ImageGen references. The edited poses are aligned and sequenced as transparent horizontal strips. The original atlases still supply the legacy fallback poses.

Powers and native `PowerUp` triggers use each class's six-frame `power` strip. The Knight raises their sword, the Mage lifts their staff, and the Ranger raises their bow through a green wind arc. All three rise out of a crouch and finish on the class's idle pose.

## Combat rigs

`HeirRig.cs` binds each class's original idle artwork to 13 named joints. The hand-authored pivots use the same 362-pixel cell as the strips, with the established foot line. The torso, head, cape, arms, grips, weapon and legs have separate weighted regions. The mesh blends the skin at the joints so the outlines stay connected during a pose.

The rig provides continuous idle motion. Traced weight regions keep the head and equipment rigid through the motion. The wounded lean acts on the whole drawing and eases across the rig and strip transition. Attacks, Skills, Powers, hit reactions, and deaths show their authored strips. Returning actions end on the same neutral drawing that the rig uses, and the rig keeps its breathing phase during the action. The victory strip plays its celebration once, then the final pose uses its own rig for continuous breathing, arm sway, and cloth motion.

## Character selection

`select-bg-current.png` is a single redraw of the Manor scene in the original illustration style. Each Heir uses their current combat design as a reference for costume and color. `select-motion.png` is the matching 1920 × 1200 mask. Red covers drifting clouds, green covers cloth, blue covers the Mage’s crystal glow, and alpha covers foreground foliage. The shader uses a repeating 30-second phase and samples the artwork in one draw. The native Dread treatment still applies after the background is drawn. If the mask is absent, the selector shows the updated still.

The background covers the visible viewport while compensating for the larger native background container. This keeps the illustrated motion in frame at the normal selector zoom.
