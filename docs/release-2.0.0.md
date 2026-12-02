# 2.0.0 — Changes since 1.0.75

This release collects every change since 1.0.75, the last public Workshop release. It covers 1.0.76 through 1.0.84 and a trait text fix. Values are given as they are now, with the 1.0.75 value in brackets.

## Requirements

- Now requires BaseLib 3.4.8 (was 3.4.7). It includes the compatibility helper for Slay the Spire 2 v0.114. The Workshop dependency installs it for you.
- Supports Slay the Spire 2 v0.111 and the v0.114 public beta.

## New class Ancients

Six new Ancient Powers replace the previous Ancients. Each changes a class rule and carries a drawback. Upgrading lowers the cost by 1. Each has its own original illustration.

- **Knight — Unbroken Vow:** Counterguard is never spent. Lose 3 HP at the end of a turn in which you played no Skills.
- **Knight — Ember Oath:** Exhausting a card on your turn gives 1 Energy, up to twice per turn. At the end of your turn, Exhaust the top card of your draw pile.
- **Mage — Unbound Codex:** Arcane Flow can draw on every Attack. Cards you would Retain are discarded.
- **Mage — Echoing Tome:** The first Skill you play each turn is played twice and costs 1 more.
- **Ranger — Endless Hunt:** Hunter Rhythm triggers every second Attack. Cards you would Retain are discarded.
- **Ranger — Quiver of Ages:** Attacks are Retained and cost 1 less that turn. Draw 1 fewer card each turn.

The old Ancients (Kingbreaker, Royal Arsenal, Arcane Conductor, Elixir of Life, Ancient Canopy and Perfect Escape) are Rare cards again. They are no longer offered as rewards. Saved decks that contain them still load.

## Starting decks

- **New starter card — Family Motto:** costs 0 and draws 1 card. Upgraded, it draws 2 and is Innate. Knight gains 3 Block, Mage gains 1 more Arcane Charge, and for Ranger it counts as an Attack for Hunter Rhythm.
- Starting decks now have 4 Strikes, 4 Guards, the class signature card and Family Motto.
- Heir Strikes deal 4 damage (5). Heir Defends grant 3 Block (4).

## Shared family cards

- The 34 shared family cards keep their rarity split (8 Common, 16 Uncommon, 10 Rare), now with 12 Attacks, 15 Skills and 7 Powers.
- **Retired:** Cold Read, Arms Vault, Spellweave, Forest Remedy, Master Plan, Burnished Legacy, Secret Thesis, Measured Breath, Alchemist's Patience and Perfect Timing. Saves that contain them still load.
- **New**, each with its own illustration:
  - **Heirloom Blade:** 7 damage. Knight gains 2 Block, Mage draws 1 card, Ranger deals 4 more damage on its third or later Attack this turn.
  - **Banner Volley:** 5 damage to ALL enemies. Knight gains 3 Vigor, Mage deals 2 more damage per Arcane Charge consumed (up to 8), and for Ranger it counts as 2 Attacks for Hunter Rhythm.
  - **Inherited Grudge:** 5 damage, dealt again if the target is Weak or Vulnerable.
  - **Lineage Strike:** 6 damage, plus 3 for each Power you have played this combat.
  - **Heraldry:** at the start of your turn, gain your class's Heraldry bonus. Knight starts each turn with Counterguard primed, Mage gains 1 Arcane Charge, and Ranger starts Hunter Rhythm with 1 Attack counted. Upgraded, it is Innate.
  - **Hearth Memory:** whenever you Retain a card, gain 3 Block.
  - **Old Grudges:** whenever you apply Weak or Vulnerable to an enemy, deal 3 damage to ALL enemies.
  - **Birthright:** 15 damage. Knight gains 8 Block, Mage does not consume Arcane Charges and deals 2 more damage per Charge (up to 10), and for Ranger it hits ALL enemies.
  - **Crown Breaker:** 12 damage. If it kills the target, gain 1 Energy and draw 2 cards. Upgraded: 14 damage and Retain.
  - **Generations:** costs 3 Energy (2 upgraded). At the start of your turn, add a random card unique to your class into your hand. It costs 0 this turn and Exhausts.
- In combat a card shows only your class's bonus; the Compendium shows all three.
- **Challenge:** 11 damage (8). Upgraded: 13 damage and 3 Vulnerable.
- **Clean Armor:** 5 Block (4), 8 upgraded (6). Knight gains 3 more Block. It still removes debuffs and no longer Exhausts.
- **Long Reach:** no longer draws a card. Still 1 Energy for 5 damage and 1 Weak.

## Class mechanics

- **Arcane Flow (Mage):** only Skills you spend Energy on grant an Arcane Charge. Cards that grant charges directly still work.
- **Hunter Rhythm (Ranger):** only Attacks you spend Energy on count. 0-cost Attacks, and Attacks reduced to 0 cost, no longer advance it. Family Motto still counts.
- **Cost discounts** now end when the discounted card is played. Discounts that last for the turn also end at the end of that turn. This includes Tower Library and the discount on Retained cards.

## Knight

- **Blood Price:** gain 2 Energy (1).
- **Banner Charge:** applies 1 Vulnerable to ALL enemies instead of granting 1 Strength, and no longer Exhausts.
- **Sword Dance:** 1 damage × 3 (2 × 3). The upgrade adds a hit (1 × 4) instead of damage.
- **Twin Cut:** the upgrade adds 2 Block instead of 1 damage per hit.
- **Royal Execution:** 24 damage (20). Upgraded: 26 damage and Retain.
- **Unbroken Wall:** 28 Block (24). Upgraded: 34 Block (30) and Retain.
- **Meteor Hammer:** no longer Exhausts.
- **Heavy Harness:** 8 Block (10), 10 upgraded (12).
- **Bloodfire Mantle:** upgraded, it deals 7 damage to ALL enemies each turn (6) and is Innate.
- **Grand Melee:** the upgrade adds a hit (3 × 6 to ALL enemies) instead of damage.
- **Serrated Spear:** the upgrade also applies 1 more Vulnerable (2 total).
- **Double Guard:** the upgrade removes Exhaust instead of lowering the cost.
- **Second Wind:** the upgrade Exhausts up to 2 cards from your hand instead of adding Block.
- **Pommel Knock:** the upgrade deals 3 extra damage per Skill instead of adding base damage.

## Mage

- **Mana Shield:** 3 Block (4), 6 upgraded. Still grants 1 Energy next turn.
- **Blood to Mana:** lose 3 HP (4).
- **Inferno Wave:** 12 damage to ALL enemies (10), 16 upgraded (14).
- **Toxic Cloud:** 5 Poison to ALL enemies (4), 7 upgraded (6).
- **Celestial Spear:** 30 damage (26), 38 upgraded (34).
- **Grand Incantation:** no longer Exhausts.
- **Arcane Missile:** the upgrade adds a hit (2 × 4) instead of damage.
- **Grand Thesis:** the upgrade grants an extra Energy next turn instead of drawing an extra card.
- **Kindle:** the upgrade grants 2 Arcane Charges instead of adding Block.
- **Venom Rune:** the upgrade applies 3 Poison per Skill instead of adding damage.
- **Rune Storm:** the upgrade deals its 6 damage every 4 cards instead of every 5, instead of adding damage.
- **Astral Mantle:** the upgrade adds Innate instead of lowering the cost.

## Ranger

- **Double Shot:** 1 damage × 2 (2 × 2), 2 × 2 upgraded (3 × 2). Strength and other damage bonuses apply to each hit.
- **Rapid Fire:** 1 damage × 3 (2 × 3). The upgrade adds a hit (1 × 4) instead of damage. Still +1 damage against Vulnerable or Poisoned targets.
- **Pursuit Volley:** applies 1 Vulnerable. +2 damage against Vulnerable or Poisoned targets (+3). The upgrade adds a hit instead of damage.
- **Heartseeker:** 9 damage and 2 Vulnerable (12), plus 5 damage against a Vulnerable or Poisoned target. Upgraded: 12 damage (15).
- **Arrow Cascade:** deals 4 damage to ALL enemies once for each other Attack played this turn.
- **Volley, Ricochet and Storm of Arrows:** the upgrade adds a hit instead of damage.
- **Razor Fletching:** the upgrade adds 1 Poison per hit instead of 1 damage per hit.
- **Mark Prey:** the upgrade adds damage only and no longer adds Vulnerable.
- **Double Dose:** upgraded, it applies 3 Poison three times (4 Poison twice).
- **Serpent Oil:** applies 5 Poison (4). The upgrade grants Retain instead of more Poison.
- **Venom Reserve:** the upgrade triples Poison instead of doubling it, at the same cost (it used to lower the cost).
- **Empty Quiver:** the upgrade draws one more card than it discarded instead of adding Block.
- **Owl Watch:** upgraded, it Scries 3 each turn and is Innate.
- **Forest Oracle and Venom Eclipse:** the upgrade adds Innate instead of a bigger number.

## Traits

- **Hero Complex:** the description no longer repeats its crown bonus, which the trait screens already show. The bonus is unchanged.

## Menus and runs

- **Compendium:** the Heir filter defaults to All Classes. Switch between Knight, Mage and Ranger to browse each pool.
- **Random character:** in solo Standard and Blitz, rolling the Heir opens the heir picker. Closing the picker keeps the same roll for your next Embark. The Random reveal shows the Heir artwork. In co-op, players using Random can choose their heir before they Ready; the choice applies if Random rolls the Heir.
- **Stuck run recovery:** if an old solo Heir record blocks embarking and no saved climb exists, the Manor offers **Clear stuck run**. It clears that record and keeps crowns, Manor upgrades and Chronicle progress. Saved climbs and their backups stay protected.
