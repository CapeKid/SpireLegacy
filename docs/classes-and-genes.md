The Knight, Mage and Ranger now use different combat loops, in addition to their separate decks and reward pools. Class passives appear as combat powers, and starter cards show their class rule in hover tooltips.

| Class | Combat loop | Starter identity |
| --- | --- | --- |
| Knight | A Skill primes the next Attack for +2 damage; the counter is consumed on attacking. | Sword Strike deals 5 damage with no extra Block. Guard gives 4 Block and prepares a counterattack. |
| Mage | Each Skill you spend Energy on adds one Arcane Charge, up to 3, and charges carry over between turns. Each Attack you spend Energy on loses 1 charge. At 3 charges the next paid Attack Overloads: it spends all charges, deals 50% more damage and draws 2 cards. Free or 0-cost cards neither build nor lose charges. Arcane Reservoir makes Overload deal double damage. | Spark has 5 base damage; Ward has 4 base Block. Skill/spell sequences build a burst. |
| Ranger | Every third Attack you pay for or discard during your turn draws 1 card and applies 1 Vulnerable. Played area Attacks mark all enemies; random Attacks and discards (Scry included) mark a random enemy. End-of-turn discards do not count. Endless Quiver increases chain draw. | Sidestep gives 4 Block without extra draw/discard; later rewards provide cycling. |

Starter genetics apply to BASIC cards, including class signatures, and remain visible in printed damage, Block and card text. Genetic modifiers stack, while class/reward cards retain their own authored values. Ordinary Strength, Dexterity and trait powers still apply on top.

| Trait | Starter-card adaptation |
| --- | --- |
| Gigantism | Attacks gain 3 base damage; Skills lose 1 base Block. |
| Dwarfism | Attacks lose 1 base damage; Skills gain 2 base Block. |
| Combative | Attacks gain 2 base damage; Skills lose 1 base Block. |
| Bookish | Attacks lose 1 base damage; Skills draw one extra card. |
| Vampirism | Starter Attacks heal 1 HP when played; healing modifiers still apply. |
| Only Heart | Starter Skills draw one extra card and lose 1 base Block. |
| Hollow Bones | Starter Skills draw one extra card. |
| Pacifist | Starter Attacks become Mercy Skills: 4 Block and 2 Poison instead of attack damage. Upgrading gives 7 Block and 3 Poison. Other starter effects remain; reward Attacks are still prohibited. |

These adaptations are in `sheets/starter_genes.json`; the class loops are in `sheets/class_mechanics.json`. Card copies are constructed from the active heir's immutable traits, so upgrades, reward choices and save reconstruction use the same rules. Innovator's mixed starting deck follows the active heir's class passive.

Version 0.5.0 contains 165 active cards: each class has 75, consisting of 30 shared and 45 unique cards. Each has 3 basic, 20 common, 36 uncommon and 16 rare cards, matching Ironclad. All 360 historical IDs remain loadable in saves. The [pool guide](card-pools.md) explains the overlapping strategies, and the [catalogue](card-catalogue.md) lists current membership. Native rewards and merchants use these curated pools. Common-Power shop requests use the game's ordinary uncommon fallback. Preflight validates size, rarity coverage, distinct rules and verified illustrations on every build.

The 188 new cards keep the existing chunky cartoon visual direction. The creator has verified the earlier startup and controls update on Steam Deck; the new expansion still needs full-run balance playtesting.
