# 0.5.0 manor and balance verification

Tested the exact production JAR in owned regular Slay the Spire 1 build 10180494 with isolated family/game data (private/release-050). User saves were untouched.

| Check | Result |
| --- | --- |
| Native input, profile persistence, staged purchases, controller navigation, crown curve and weak starters | 51 assertions |
| Native class pools, copies, targeting, queued effects and passives | 2777 assertions; 225 class/card cases |
| Native ordinary/boss rewards with Question Card/Crown/Shard | 600 calls; 4680 assertions |
| Native shops, class/genetics behavior | 2019 assertions; three merchants |
| Card upgrades / trait constructors | 360 cards / 63 traits |
| Live combat engines | 112 assertions across 15 scenarios |

Input tests send characters and Enter/Escape through the actual in-game input processor. They check delayed name saving, cancelling, empty names, crown bounds, cart prerequisites and total prices, no mutation during selection, atomic persistence failure, idempotent/overflow-safe settlement and controller navigation/activation through native input actions. Visual review: [name editor](../media/family-name-editor-050.png), [full traits](../media/trait-details-050.png), [purchase confirmation](../media/purchase-review-050.png), [banner in combat](../media/family-banner-combat-050.png).

New live scenarios play upgraded Cold Read through the native card/action queue and verify two draws plus two discards; Master Plan makes only the current hand free and native No Draw prevents further draws until its native end-turn removal; Enchanted Ink discounts one eligible card or two when upgraded. Existing discard, exhaust, retention, sequence, Scry and Wound scenarios pass with revised values. Preflight rejects repeatable zero-energy positive-draw base/upgrade combinations in the active pools.

Balance auditing reads the actual native card library, base and upgraded, into private test output. The [manor and balance guide](manor-and-balance.md) documents reference comparisons, deficits and crown examples. All 360 registered mod cards receive the pass, while draft membership remains 75/class. JAR SHA-256: `C7874D90D2347B5192309C5826279066CDA285484079C43F308A81529E384FA8`.

Full-run balance/win-rate analysis and physical Steam Deck testing of 0.5.0 remain pending. Automated checks establish behavior, not final difficulty. Earlier native results follow as historical records.

# 0.4.0 shared-pool verification

Each class has 75 cards (3 basic / 20 common / 36 uncommon / 16 rare), matching the owned Ironclad reference. There are 30 identical shared cards plus 45 unique cards per class: 165 distinct active IDs and 225 class/card memberships. All 360 historical IDs remain registered for saved decks.

The exact production JAR was tested in the owned regular Slay the Spire 1 Windows build 10180494 with isolated game and family saves (private/shared-pools-040).

| Release check | Result |
| --- | --- |
| Native pools, copies, targeting, queued effects and shared passive interactions | 2,799 assertions; 225 class/card cases |
| Native card upgrades and trait construction | 360 upgrades; 63 traits |
| Native rewards with ordinary/boss rooms and Question Card/Crown/Shard | 600 calls; 4,680 assertions |
| Native merchants and class/genetics behavior | 2,019 assertions; three merchants |
| Live engine scenarios | 102 assertions across 11 scenarios |

Checks verify exact rarity counts, 30 shared/45 unique membership, no foreign/legacy entries or duplicate IDs in ordinary pools, and shared Skills/Attacks using the selected class passive. Every shared card is exercised in all three classes. Native Ranger Question Card boss rewards rendered four distinct rares, including shared Comet Calendar, Guardian Angel and Mirror Manuscript alongside unique Falcon Courier. [Boss reward](../media/boss-reward-040.png). [Shared cards in the native renderer](../media/shared-core-040.png).

Release JAR SHA-256: `21594A30FDBF9F17FAB812E99040D43BCD96ACEA3B227607B9EC9E29A6A44216`. The official uploader updated existing private Workshop item 3816067184. Steam downloaded the identical JAR; a subscribed-only cold launch with an empty local mods directory and fresh content/family data reached Mage combat, passed all class/shared membership checks (2,791 assertions in that starting fixture), and produced four distinct Ranger boss rares with Question Card. Full-run balance and physical Deck playtesting of 0.4.0 remain pending; the content preparation, controller and platform bootstrap code is unchanged.

# 0.3.0 expanded-build verification

The final release registers 360 cards: 120 per class, with 117 reward/shop cards in each separate class library. Tests use the owned regular Windows Slay the Spire 1 build 10180494 and isolated game/family data.

| Release check | Result |
| --- | --- |
| Constructors, copies, targeting and queued effects | 360 cards; 3,843 assertions |
| Native card upgrades and trait-power construction | 360 upgrades; 63 traits |
| Native reward generation | 600 calls; 4,680 assertions |
| Native shops/class behavior | 2,019 assertions; three merchants |
| Live engine scenarios | 102 assertions across 11 scenarios |

The live scenarios play cards through the native card queue and wait for actions to finish. They verify per-card discard rewards, the manual-discard patch, once-per-turn Tailwind and its turn reset, exclusion of end-turn discards, exhaust-all-non-Attacks, exhaust-triggered area damage, exhausted-pile scaling/cap, native retained growth/Establishment, third-Skill Block and delayed Energy, third-Attack Vigor for the following Attack, Scry-triggered Block, complete hand refill and native Wound creation. Power factories also require a valid renderable flash icon.

The exact final production JAR passed 3,843 combat/card assertions, including native library registration and membership of every one of the 117 reward cards in each class. All 360 upgrades, 600 native reward calls / 4,680 assertions, 2,019 shop/class checks / three merchants, and 102 live engine assertions passed. All 135 new illustrations were generated individually with built-in imagegen and reviewed in labeled class sheets; all 360 resource images passed dimensions, unique-hash and reference checks. Windows, Linux and Workshop archives contain the same JAR and exclude game files and saves. Full three-act balance playtesting and a physical Deck playthrough of the new card expansion remain outstanding. The existing Deck content-reader/bootstrap and save paths are unchanged.

Release JAR SHA-256: `D5E6D9306F2C5044B7B250699F6B6A8B4CC908E990612254CADFACF2053BEFAD`. Native renderer samples: [Mage](../media/mage-cards-030.png), [Ranger](../media/ranger-cards-030.png). The native Ranger Question Card boss reward displays four distinct rares, including Forest Oracle and Venom Eclipse: [framebuffer](../media/boss-reward-030.png). The official uploader successfully updated existing private item 3816067184. Steam downloaded the same verified JAR. A subscribed-only launch with an empty local mods directory and fresh isolated data loaded 0.3.0, registered 360 cards, reached combat and produced four distinct Ranger boss rares with Question Card (Hunt Without End, Perfect Escape, Ghost Luggage and Snipe).

# 0.2.0 card-pool verification

The release JAR was built from strict preflight and tested in the owned Slay the Spire 1 regular Windows build 10180494 (v2.3.4 / 12-18-2022), with isolated game and family saves.

| Check | Result |
| --- | --- |
| Owned Ironclad reference | 75 cards: 3 basic, 20 common, 36 uncommon, 16 rare |
| Each heir class | Same 75-card count and rarity split; 72 reward/shop cards |
| Card constructors, copies, upgrades, targets and native action queues | All 225 cards; 1,945 assertions |
| Native reward entry point | 600 calls; 4,680 assertions |
| Native merchants, class loops and starter genetics | 2,019 assertions; three merchants |
| Card upgrades and trait loading | 225 upgrades; 63 trait-power constructors |
| Original card images | 225 distinct verified 250 x 190 resources; 188 new illustrations |
| Windows, Linux and Workshop archives | All contain the same release JAR and exclude game files and saves |

Reward cases cover every class, ordinary and boss rooms, no count relic, Question Card, Busted Crown, both count relics, and Question Card plus Prismatic Shard, over 20 seeds. Boss choices retain rare rarity and the relic-adjusted count. The removed RewardPools replacement is absent from the clean release JAR. The actual Ranger Question Card check rendered four distinct rares: Perfect Escape, Master Plan, Perfect Timing and Storm of Arrows. [Boss reward screenshot](../media/card-pool-boss-reward.png).

Combat checks cover Block-based and conditional damage, stable HP costs on upgrade, recurring draw-power costs, retrieval upgrades, combo previews versus the native card queue, and Hunter Rhythm marking both enemies for an area Attack, including a native Cleave supplied by Prismatic Shard. Live combat also exercised Poison doubling, area attacks, Block per card played, Mage charge preparation and the native Scry selection interface. [Scry screenshot](../media/card-pool-scry.png).

All artwork was generated individually using built-in imagegen with the existing class artwork as style references. Full originals are saved under art/originals; prompts, exported paths and SHA-256 hashes are in sheets/card_art.json. Labeled reviews: [Knight](../media/card-art-knight.png), [Mage](../media/card-art-mage.png), [Ranger](../media/card-art-ranger.png).

These checks verify implementation and integration. Full three-act balance playtesting and a fresh physical Deck playthrough of 0.2.0 remain outstanding. The creator already verified the earlier startup/controls update on Deck with both Steam Linux Runtime and Proton.

## Workshop delivery

The official uploader updated private item 3816067184. Steam downloaded the same release JAR (SHA-256 D446392B864A2F0CCD5E818E8E66C3344037B1A96C1A31B2BE928F8FA8084C67). A subscribed-only Windows launch with an empty local mods folder and fresh isolated data prepared all 66 owned sprites, registered all 225 cards, reached combat and generated four distinct Ranger boss rares with Question Card.

## Heir cards never reach other characters (#237)

Decision (Seth, 2026-12-14): Heir cards are not offered to any other character, even where a card could work. Native characters draw only native pools; this is deliberate, not a gap.

| Route | Handling |
| --- | --- |
| Splash, The Lovers, Orobas options, Blitz prismatic shop entry, custom-run modifier picks | `RandomCharacterCardPools` replaces the pool and character lookups with lists that skip `FamilyCardPool` and `HeirCharacter`. The last three are patched only on branches that have them. |
| Kaleidoscope | `KaleidoscopeCardPools` skips `FamilyCardPool`. |
| Prismatic Gem | Native owners keep native pools. An Heir owner gets the recipient-correct frozen class pool (`PrismaticPoolOwnership`, #125). |
| Colorful Philosophers | Offers only the fixed native pool list (`CardPoolColorOrder`), so no patch is needed. |
| Bottled Song, Ocarina | Pick only Wah, Cho and Ki melody cards. Heir cards have no melody tags, so no patch is needed. |

Re-check this table when a game update adds a route that reads `UnlockState.CharacterCardPools` or `ModelDb.AllCharacterCardPools`.
