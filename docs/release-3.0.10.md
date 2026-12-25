# 3.0.10 — Card reworks and a stronger start

Public release notes: everything since 3.0.4, the previous public version. The private 3.0.5 to 3.0.9 builds have their own notes.

## Requirements

- Requires BaseLib 3.4.8. The Workshop dependency installs it for you.
- Supports Slay the Spire 2 v0.111, v0.114 and v0.115.

Most cards no longer Retain, and fewer cards draw. Each card that lost Retain or card draw has a new effect or new numbers. Upgraded values are in parentheses.

## New families

- A new family's first solo climb now starts with Neow. It used to skip Neow and go straight to a fight.
- The first time your family earns crowns, it gets at least 67. That is enough for the first level of Living Quarters plus the first level of Blacksmith (+1 Strength) or Armory (+1 Dexterity). This happens once per family, and larger payouts don't change.
- Existing families that have never earned crowns get this too.

## Fixes

- Works around a rare Slay the Spire 2 crash that could happen while the game was loading, usually right after leaving a run, with any character. Loading screens can take a fraction of a second longer.
- The game starts slightly faster with the mod, which no longer writes about 1,900 needless warnings to the log.

## Shared cards

- Battle Meditation: Gain 4 (6) Vigor. Scry 3 (5). No longer draws or discards.
- Reforge: Gain 4 (7) Block. Exhaust a card; if you do, Upgrade a card in your hand for this combat. No longer draws.
- Memory Prism: Return a card from your discard pile to your hand. If it is a Skill, gain 4 (6) Block. If it is an Attack, gain 4 (6) Vigor. No longer Retains.
- Eternal Bookmark: Choose a card in your hand. At the start of each turn, it returns to your hand from your draw or discard pile.
- Hearth Memory: At the end of your turn, gain 2 (3) Block for each card left in your hand.
- Crown Breaker: Deals 14 (18) damage. The upgrade no longer adds Retain.
- Mirror Manuscript: No longer Retains.
- Clean Armor: The Ranger now gains 3 Vigor instead of drawing a card.

## Knight

- Sword Dance: Deals 2 (3) damage 3 times, and hits once more if you have 2 or more Discipline. No longer Retains.
- Patient Riposte: Deals 6 (8) additional damage if you have lost no HP to enemies since your last turn. No longer Retains.
- Royal Execution: Deals 20 (26) damage. The upgrade no longer adds Retain.
- Unbroken Wall: Gain 20 (26) Block and 1 (2) Discipline. The upgrade no longer adds Retain.
- Bulwark: Whenever you lose HP from a card, gain 4 (6) Block. No longer gives Block at the end of your turn.

## Mage

- Ember Dart: Deals 1 (2) damage, plus 3 (4) if you have 2 or more Arcane Charges. No longer Retains.
- Rewrite: Transform a card in your hand into a random (upgraded) Mage card for this combat. It costs 0 this turn. No longer draws or Exhausts a card.
- Fireball: Gain 1 Arcane Charge if it does not Overload. No longer Retains.
- Rune Detonation: No longer Retains.
- Warding Verse: Gain 3 (5) Block, and 3 more if you have played 2 other Skills this turn. No longer Retains.
- Geode Ward: Gain 12 (15) Block. Costs 1 less if you Overloaded this turn. No longer Retains.
- Sun in a Bottle: Deals 6 (7) additional damage for each time you Overloaded this combat. No longer Retains.
- Moonstone Lance: Deals 5 (7) damage. If it Overloads, it applies 2 (3) Vulnerable instead of dealing its bonus damage.
- Hourglass: The upgrade now draws 1 card instead of adding Retain.
- Tower Library: The first card you play each turn that costs 2 or more costs 1 less.
- Book of Embers (public beta only): Whenever you Overload, apply 1 (2) Weak to ALL enemies. No longer gains Arcane Charges when you Exhaust a card, and the upgrade no longer lowers its cost.

## Ranger

- Hidden Knife: Deals 2 (4) damage. Each time it is discarded during your turn, it deals 4 (6) damage to a random enemy. No longer draws or Exhausts.
- Reposition: Gain 5 (8) Block. Discard 1 card. Next turn, gain 1 Energy. No longer draws.
- Snipe: Deals 16 (20) damage, and 10 more if it triggers Hunter Rhythm. No longer Retains or Exhausts, and the upgrade no longer lowers its cost.
- Ambush: Deals 6 (8) additional damage if it is the first card you play this turn. No longer Retains.
- Double Dose+: Applies 4 Poison twice (was 3 Poison three times).
- Venom Reserve: Apply 4 (6) Poison. When you discard it during your turn, it applies 4 (6) Poison to a random enemy, at most once per copy each turn. No longer doubles Poison, Retains or Exhausts.
- Black Arrow: Deals 13 (15) damage. Applies 3 (4) Poison, plus 2 for each card you discarded this turn, up to 3 cards.
- Long Vigil: Deals 12 (15) damage, plus 6 (7) for each time you triggered Hunter Rhythm this combat. No longer Retains.
- Serpent Oil: Apply 5 (8) Poison, then double it. The upgrade no longer adds Retain.
- Patient Perch: At the end of your turn, if you played 2 or fewer Attacks, gain 1 Energy next turn.
- Endless Hunt: No longer discards the cards you would Retain.
- Pocket Arsenal (public beta only): Now also draws 1 card. No longer Retains.
