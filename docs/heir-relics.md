# Heir-exclusive relics

The Heir character pool starts with two common, three uncommon, and two rare relics. Every ordinary heir class can find all seven. Pacifist excludes Training Dummy and Family Seal, which need playable Attacks, and Triune Crest, which mostly makes them. Triune Crest follows the active class. Family Bloodline is the starter.

| Relic | Rarity | Effect | Balance reference |
| --- | --- | --- | --- |
| Heirloom Brooch | Common | The first time you play your class card (Shield Bash, Flame Barrier, or Steady Aim) each combat, it is played twice. | One free repeat of a weak starting card. The text names only your own class card, and the relic is not offered once that card has left your deck. |
| Training Dummy | Common | The first time each turn an Attack leaves you with Block, gain 1 Vigor for your next Attack. | One Vigor per turn after a guarded Attack; it applies to every hit of the next Attack. Vajra grants 1 Strength to every Attack without this condition. |
| Threadbound Ledger | Uncommon | The first time you Exhaust a card during your turn, draw 1 card. | One draw per turn, compared with Dark Embrace drawing for every Exhaust. |
| Wayfarer Ribbon | Uncommon | The first card you play each combat returns to your hand. | Playing it again costs its Energy again. A Power or an Exhausted card does not return and still uses up the Ribbon. |
| Triune Crest | Uncommon | The first time each combat you fill Discipline, Overload, or trigger Hunter Rhythm, add a random card from another heir class to your hand. It costs 0 this turn. | The card is gone after the combat. Some cards depend on the other class mechanic and do little. |
| Legacy Hourglass | Rare | Once per combat, if you end a turn with at least 2 unspent Energy, gain 3 Energy and draw 2 cards at the start of your next turn. | Bank Energy when you have a weak hand or can afford to wait. |
| Family Seal | Rare | Once per combat, after you play an Attack, a Skill, and a Power, your next Attack or Skill is played twice. | The three card types can be played on different turns. |

The original seven relics can appear in normal merchant relic slots. Family Charter occupies the shop-only slot and is available to every Heir class.

These are conditional or bounded rewards, not manor replacements. They do not grant crowns, permanent family stats, passive healing or recurring Energy every turn. Relic Block follows the native unpowered Block rules. Vigor affects every hit of the next Attack, as it does for native cards. Native draw prevention and hand limits apply.

## Eligibility and acquisition

The native relic grab bag merges shared and selected-character relics, filters out Starter rarity, and supplies elite/event/chest rewards and merchant stock. The additions use that mechanism without a global reward patch. They are not added to the shared pool or native character pools. Family Bloodline retains its existing ID and inheritance behavior. Other characters keep their original pools.

New relics enter the grab bag when a new climb starts. Existing saved climbs retain their saved bag; this update preserves their progress rather than repopulating or duplicating their rewards. A newly acquired relic uses native reward/shop ownership, counters, hover descriptions and controller focus. There is no custom targeting UI.

## Limits and saves

Turn-limited effects record the turn before granting their bonus. Combat-limited effects claim before drawing or applying effects. Family Seal saves its card type progress until the combat ends. Legacy Hourglass saves whether its reward is waiting for the next turn. Used and unused appearance persists alongside the counters.

Native run saves preserve all acquired relic identities. The game controls its combat checkpoint behavior; an actual restarted combat receives normal fresh-combat limits. Existing family files, crown settlement, manor upgrades, saved card IDs and starter snapshots are unchanged. Full-run balance and physical Steam Deck validation remain playtesting tasks.

## Artwork and development

The 128px SVG icons and their separate white selection outlines are original CapeKid artwork, MIT. They use broad silhouettes, dark outlines and the existing family palette. `scripts/author-heir-relics.py` reproduces them; `sheets/relic_art.json` records file paths, SHA-256 and provenance. No extracted assets, external images or image fonts are used. Native inventory, outline, reward and large-icon views resolve these packaged textures through registered cache paths, including native call sites that inline texture getters.

`sheets/heir_relics.json` records rules, rarity, build role and current native comparisons. Both branch APIs are built from owned assemblies. `scripts/sts2-relic-check.py regular` (or `beta`) runs the opt-in private-profile bridge checks for native reward/shop eligibility and acquisition, all three classes, limits and reset behavior, saved claims/type masks/status, run save/resume, artwork and native relic focus. It also repeats existing card/reward checks. No test bridge is active in normal launches.

## Family Chronicle additions

Guardian Knot, Scholar Bookmark, and Trail Compass join the reward and shop pool for all heirs once their class lessons are recorded. Guardian Knot returns the damage of the first fully Blocked hit each combat; only that one hit of a multi-hit attack counts. Scholar Bookmark adds the last deck card you played to your next opening hand, on top of the normal draw; cards made during combat do not count, and the chosen card is saved with the run. Trail Compass gives 2 Strength or 2 Dexterity for the turn after your first card resolves; an opening Power gives nothing. Their original icons and outlines are included in the same authoring script and art manifest. The eligible run pool uses the saved family unlock snapshot. [Family Chronicle requirements, rewards and migration](family-chronicle.md)

## Family Charter

On the first turn of each combat, Family Charter primes Knight Counterguard, gives the Mage one Arcane Charge, or brings Ranger Hunter Rhythm one paid Attack closer. The bonus combines with Heraldry up to the next activation for Knight and Ranger. It applies only to the relic owner.
