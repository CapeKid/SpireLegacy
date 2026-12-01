# 1.0.83 — Changes since 1.0.75

This release collects every change from 1.0.76 through 1.0.82. The game code is the same as 1.0.82; only these notes are new.

## Requirements

- Now requires BaseLib 3.4.8 (was 3.4.7). It includes the compatibility helper for Slay the Spire 2 v0.114.0. The Workshop dependency installs it for you.

## New class Ancients

Six new Ancient Powers replace the previous Ancients. Each changes a class rule and carries a drawback. Upgrading lowers the cost by 1. Each has its own original illustration.

- **Knight — Unbroken Vow:** Counterguard is never spent. Lose 3 HP at the end of a turn in which you played no Skills.
- **Knight — Ember Oath:** Exhausting a card on your turn gives 1 Energy, up to twice per turn. At the end of your turn, Exhaust the top card of your draw pile.
- **Mage — Unbound Codex:** Arcane Flow can draw on every Attack. Cards you would Retain are discarded.
- **Mage — Echoing Tome:** The first Skill you play each turn is played twice and costs 1 more.
- **Ranger — Endless Hunt:** Hunter Rhythm triggers every second Attack. Cards you would Retain are discarded.
- **Ranger — Quiver of Ages:** Attacks are Retained and cost 1 less that turn. Draw 1 fewer card each turn.

The old Ancients (Kingbreaker, Royal Arsenal, Arcane Conductor, Elixir of Life, Ancient Canopy and Perfect Escape) are Rare cards again. They are no longer offered as rewards. Saved decks that contain them still load.

## Shared family cards

- The 34 shared family cards keep their rarity split (8 Common, 16 Uncommon, 10 Rare), now with 12 Attacks, 15 Skills and 7 Powers.
- **Retired:** Cold Read, Arms Vault, Spellweave, Forest Remedy, Master Plan, Burnished Legacy, Secret Thesis, Measured Breath, Alchemist's Patience and Perfect Timing. Saves that contain them still load.
- **New:** Heirloom Blade, Banner Volley, Inherited Grudge, Lineage Strike, Heraldry, Hearth Memory, Old Grudges, Birthright, Crown Breaker and Generations, each with its own illustration.
- **New starter card — Family Motto:** costs 0 and draws 1 card. Upgraded, it draws 2 and is Innate. Starting decks now have 4 Strikes, 4 Guards, the class signature card and Family Motto.
- Family Motto, Heirloom Blade, Clean Armor, Banner Volley, Heraldry and Birthright give an extra effect based on your heir's class. In combat a card shows only your class's bonus; the Compendium shows all three.
- Clean Armor grants 5 Block (8 upgraded), still removes debuffs, and no longer Exhausts.

## Class mechanics

- **Arcane Flow (Mage):** only Skills you spend Energy on grant an Arcane Charge. Cards that grant charges directly still work.
- **Hunter Rhythm (Ranger):** only Attacks you spend Energy on count. 0-cost Attacks, and Attacks reduced to 0 cost, no longer advance it. Family Motto still counts.
- **Cost discounts** now end when the discounted card is played. Discounts that last for the turn also end at the end of that turn. This includes the discount on Retained cards.

## Card balance

- **Long Reach:** no longer draws a card. Still 1 Energy for 5 damage (8 upgraded) and 1 Weak.
- **Arrow Cascade:** deals 4 damage to all enemies once for each other Attack played this turn.
- **Pursuit Volley:** 2 damage × 2 (was 1 × 2). Deals 4 extra damage to a Vulnerable or Poisoned target (was 3). Now applies 1 Vulnerable.
- **Banner Charge:** no longer grants Strength. It applies Vulnerable to all enemies instead, and no longer Exhausts.
- **Grand Incantation** and **Meteor Hammer** no longer Exhaust.
- **Double Shot:** two hits of 0 damage, or 1 damage upgraded (was 2 per hit). Strength and other damage bonuses apply to each hit.
- **Mana Shield:** 3 Block, 6 upgraded (was 4). Still grants 1 Energy next turn.
- **Heavy Harness:** 8 Block, 10 upgraded (was 10 and 12).
- **Serpent Oil:** applies 5 Poison (was 4). Its upgrade grants Retain instead of more Poison.
- **Grand Thesis+:** grants an extra Energy next turn instead of drawing an extra card.
- **Generations:** costs 3 Energy, or 2 upgraded.

## Upgrades that change how a card plays

30 card upgrades now add a hit, an effect or a keyword instead of only raising numbers.

- **One more hit, same damage per hit:** Twin Cut (2×3, 2 Block), Sword Dance (2×4), Grand Melee (3×6 to all enemies), Arcane Missile (2×4), Ricochet (3×5), Razor Fletching (2×3, 2 Poison per hit), Volley (4×4), Rapid Fire (2×4), Pursuit Volley (2×3), Storm of Arrows (3×5 to all enemies), Meteor Hammer (5×4) and Starfall (5×4 to all enemies).
- **Double Dose+** applies 3 Poison three times.
- **Double Guard+** (still 1 Energy) and **Merciless+** (still 6 damage) no longer Exhaust.
- **Royal Execution+** deals 22 damage and gains Retain. **Crown Breaker+** deals 14 damage and gains Retain. **Unbroken Wall+** grants 26 Block and gains Retain.
- **Venom Rune+** applies 3 Poison per Skill, and **Pommel Knock+** deals 3 extra damage per Skill. Their base damage is unchanged.
- **Venom Reserve+** triples Poison instead of doubling it, at the same cost.
- **Rune Storm+** deals 6 damage to all enemies every 4 cards instead of every 5.
- **Astral Mantle+** keeps its cost and gains Innate. **Bloodfire Mantle+**, **Owl Watch+**, **Forest Oracle+** and **Venom Eclipse+** also gain Innate instead of a bigger number.
- **Kindle+** grants 2 Arcane Charges.
- **Second Wind+** Exhausts up to 2 cards from your hand.
- **Empty Quiver+** draws one more card than it discarded.

## Menus and runs

- **Compendium:** the Heir filter defaults to All Classes. Switch between Knight, Mage and Ranger to browse each pool.
- **Random character:** in solo Standard and Blitz, rolling the Heir opens the heir picker. Closing the picker keeps the same roll for your next Embark. The Random reveal shows the Heir artwork. In co-op, players using Random can choose their heir before they Ready; the choice applies if Random rolls the Heir.
- **Stuck run recovery:** if an old solo Heir record blocks embarking and no saved climb exists, the Manor offers **Clear stuck run**. It clears that record and keeps crowns, Manor upgrades and Chronicle progress. Saved climbs and their backups stay protected.
