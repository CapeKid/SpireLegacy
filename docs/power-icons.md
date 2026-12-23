# Power icon audit

## Original art for issue #257

The original icons live under `heir/presentation/` and are assigned in `LegacyPower.OriginalIcon`; they replace the native icon for these powers. The class counter shows the owner's class icon, and the class mechanic tooltip shows the Discipline icon for the Knight and the class icon for the Mage and Ranger. `PowerIconOracle` checks each assignment. Each filename starts with `power-`. The packed icon is 64×64 and the `-big` variant is 256×256. Both sizes use the same design and have transparent padding.

| Power or keyword | Art filename stem after `power-` |
| --- | --- |
| Knight Discipline, Mage Arcane Charges, Ranger Hunter Rhythm counters | `class-knight`, `class-mage`, `class-ranger` |
| Discipline keyword | `discipline` |
| Bastion, Unbroken Vow, Endless Hunt | `counterguard_plus`, `unbroken_vow`, `endless_hunt` |
| Charge Persist, Reservoir | `charge_persist`, `reservoir` |
| Toxic Theory, Book of Embers, Arcane Tether | `arcane-charge-gain` |
| Heraldry, Quarry | `heraldry`, `quarry_mark` |
| Unbound Codex, Generations, Lead the Hunt, Foresight | `unbound_codex`, `generations`, `lead_the_hunt`, `foresight` |

The two PNG sizes were prepared from original built-in ImageGen artwork. `sheets/presentation_art.json` records their paths and hashes.

## Original Block power art for issue #259

Plating's helmet implies Block that decays each turn, so these eight Block powers now use original art in game instead. They use the same `heir/presentation/power-<key>.png` and `heir/presentation/power-<key>-big.png` paths and sizes.

| Power | Key | Design |
| --- | --- | --- |
| Light Pack | `discard_block` | Tipped satchel, slipping card and buckler |
| Woven Incantation | `skill_block` | Buckler wrapped in violet thread |
| Forest Oracle | `scry_block` | Lifted card and oak-leaf shield |
| Iron Furnace | `status_furnace` | Iron stove burning a crumpled card |
| Hearth Memory | `hearth_memory` | Fireplace and card on its mantel |
| Sworn Protector | `sworn_protector` | Clasped gauntlets and kite shield |
| Metallicize | `metallicize` | Steel breastplate on an anvil |
| Plated | `plated` | Overlapping plates with a dented edge |

## Native icon assignments

Eternal Bookmark (`retained_draw`) inherited the Strength sword from the shared custom-power fallback. The same fallback affected unrelated draw, Block, Energy, Retain, recovery and triggered-damage powers. Castle Heart was the only custom exception.

Both the status-bar and tooltip icons now use one explicit source:

| Effect | Native artwork |
| --- | --- |
| Draw (Rune Familiar, Arcane Conductor, Second Quiver) | Draw Cards Next Turn: card with a plus sign |
| Block (Woven Incantation and other Block engines) | Plating: metallic helmet, also used by Castle Heart |
| Block next turn | Block Next Turn |
| Energy (Arcane Meter, Tailwind, Berserk, Tower Library, Patient Perch) | Energy Next Turn: lightning bolt |
| Retain / card planning | Well-Laid Plans or Retain Hand |
| Recovery (Ghost Luggage, Prophecy Return, Eternal Bookmark) | Rebound: return arrow |
| Next-Attack bonus | Vigor |
| Repeated Attack | Echo Form |
| Delayed Poison (Venom Reserve) | Noxious Fumes |
| Triggered damage | Inferno: fiery impact |
| Class charges / Reservoir | Focus |

Native power aliases reuse their corresponding native artwork. A new custom power must receive an explicit icon assignment rather than silently inheriting Strength. Artwork conveys the effect category; each power's existing description still specifies its triggers and timing. No mechanics, IDs, save fields or card text change.

Validation: Release build and design preflight passed. The isolated native test bridge loaded both icon sizes for all 51 generated power identities on regular v0.107.1 and public-beta v0.111.0 (204 texture-path checks). It rejects unrelated Strength icons and explicitly checks Eternal Bookmark's small and large draw paths. Exported icons were visually reviewed; Block engines use the metallic helmet after that review. See [power-icons-checks.json](power-icons-checks.json) for paths, dimensions and tested DLL hashes. Published in 1.0.51 to both Workshop listings on November 3, 2026; all 539 files per listing were downloaded and verified against the tested packages. See [workshop-1.0.51-delivery.json](workshop-1.0.51-delivery.json).
