# Heir presentation

Knight uses warm gold, Mage uses lavender, and Ranger uses green. Original family crests appear on the energy counter, card energy icons, map marker and auxiliary character icons. Existing selection portraits and combat sprite sizing are preserved.

Played cards trail a class-colored ribbon and crest. The ribbon lives outside the native crest fade/scale container, so it is visible immediately and keeps a constant world scale. Combat sprites follow the native body facing, including both sides of the crab fight; co-op rest-site sprites follow their native slot flip. A family-chevron transition replaces the Ironclad selection wipe. Architect attacks use original sword strokes, arcane rays or arrow volleys for the active class. Rest/shop sprites breathe subtly without changing their baseline size, react to rest/smith choices and their owning player’s shop purchases, and keep the existing class death animation.

Attack, cast, death, selection and transition cues are original synthesized PCM audio. Class mechanics have their own cues: `prime` plays when Counterguard is primed, an Arcane Charge is gained or Quarry Call marks enemies; `release` plays when Counterguard or Arcane Flow is spent and when Hunter Rhythm triggers. They respect the game's master and SFX volume settings. Yummy Cookie has a shield, star or arrow icing variant for the owning heir; its upgrade effect is unchanged. The active run's saved Bloodline snapshot determines identity even after settlement selects the next heir.

In a run, select the small family crest on the Heir's top-bar portrait to open the Manor and read the active traits. The crest's hover tip lists the traits. With a controller, move left from HP in the top bar to focus the crest. The crest hides while the Compendium is open.

The co-op treasure room uses original rock, paper, scissors and pointing textures for each class. The native room still positions and animates the hands. `sheets/hand_art.json` records the source and SHA-256 of the 12 packaged PNGs. The original illustrations use the Heir's costumes and the native 424 × 1200 canvas geometry.

`scripts/author-heir-presentation.py` reproduces the 57 original MIT vector, audio, scene and material files, and `sheets/presentation_art.json` records their provenance and SHA-256 hashes. Packaging verifies each file and includes it in both distribution routes. No game artwork or audio is included.

Native gameplay containers and hidden Spine positioning scaffolding remain in use. Heir-only hooks replace the visible identity and audio; native characters retain their own resources and behavior. Native checks cover regular/public-beta resource loading, actual energy/map/cookie widgets, paid card resolution, sound routing, transition loading and room responses. Seth accepted the presentation on a physical Steam Deck for 2.0.14.

See [the presentation audit](adversarial-presentation.md) for paid-play, room/ending, resource-lifetime and owner-isolation coverage and explicit device/renderer gaps. Missing/corrupt illustrations produce path-bearing diagnostics; temporary decoded image buffers are disposed, and disposed cached textures are recreated.
