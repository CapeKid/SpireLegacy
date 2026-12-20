# 3.0.0 — Discipline, Overload and Hunter Rhythm

Everything that changed since 2.0.17, the last public release.

## Requirements

- Requires BaseLib 3.4.8. The Workshop dependency installs it for you.
- Supports Slay the Spire 2 v0.111, v0.114 and v0.115.

## Knight — Discipline

- Discipline replaces Counterguard. At the start of your turn, gain 1 Discipline (up to 3) if no enemy made you lose HP since your last turn. Each Discipline adds 1 damage to every hit of your Attacks. Losing HP to an enemy, including Thorns, removes all Discipline.
- Attack cards in your hand show their Discipline damage before you choose a target.
- Bastion: your Discipline can reach 5 instead of 3 (was +1 Counterguard damage).
- Unbroken Vow (Ancient): enemy damage removes only 1 Discipline, and it no longer costs HP on turns without a Skill.
- Fortify: 6 Block (was 7). If you have no Discipline, gain 1.
- Pommel Knock: 2 additional damage for each Discipline (was for each Skill played this turn).
- Sweeping Edge: gain 1 Discipline if it hits 2 or more enemies.
- Tower Guard: gain 1 Discipline instead of 1 Strength if you already have Block. It no longer Exhausts.
- Shield Drill: also gains 1 Discipline.
- Grit Teeth: until your next turn, enemy damage removes only 1 Discipline.
- Veteran Training: at the start of your turn, if you have Discipline, draw 1 card. It no longer costs HP.
- Unbroken Wall: 20 Block (was 28) and gains 1 Discipline.
- Royal Execution: 20 damage (was 24), and 50% more damage at or below half HP (was double). It costs 1 less for each Discipline and loses the Discipline it used.
- Sword Dance: the upgrade adds 1 damage per hit instead of a fourth hit.
- Siege Tomorrow: 2 Energy next turn (was 3).
- King's Ransom no longer Exhausts.

## Mage — Arcane Charges and Overload

- Each Skill you spend Energy on grants 1 Arcane Charge, up to 3, and charges carry over between turns. Each Attack you spend Energy on loses 1 charge. At 3 charges, your next paid Attack Overloads: it spends all charges, deals 50% more damage and draws 2 cards. 0-cost cards and replays don't change your charges. (Previously charges were drawn on your next Attack and cleared at the end of each turn.)
- Celestial Spear (27 damage, was 30), Starfall and Moonstone Lance pay off when they Overload. Rune Detonation gains 1 Energy if it Overloads.
- Witchfire, Inferno Wave and Mana Burn pay off if you Overloaded this turn.
- Arcane Reservoir: Overload deals double damage instead of 50% more. The upgrade lowers the cost to 0.
- Spell Surge costs 1 (was 3): your first paid Attack each turn doesn't lose a charge.
- Infinite Script: Overload also gains 1 Energy.
- Unbound Codex (Ancient): Overload triggers at 2 charges instead of 3, with no drawback.
- Overcharge gains 1 charge (was 2) and no longer costs HP.
- Mana Shield: 1 Block plus 2 for each Arcane Charge (was 3 Block). The upgrade adds 2 Block (was 3).
- Perfect Ward costs 2. The upgrade lowers the cost to 1 instead of adding Retain.
- Warding Verse: 3 Block (was 2), and gains 1 Block each time it is Retained, until played.
- Returned Prophecy: the returned card costs 0 that turn. The upgrade lowers Returned Prophecy's cost to 0.
- Hourglass costs 0 (was 1).
- Rune Storm triggers every 4 cards (upgraded: every 3), was 5 (upgraded: 4).
- Chilling Words: 4 Block (was 2).

## Ranger — Hunter Rhythm

- Volley hits 2 more times, Barbed Arrow applies 3 more Poison, and Hooked Arrow returns 1 more card when they trigger Hunter Rhythm.
- Patient Hunter: next turn, Hunter Rhythm starts with 1 Attack counted (was draw 2 next turn).
- Falcon Courier: 14 damage (was 10) and no longer Exhausts when played. Discarding it during your turn Exhausts it and gains 2 Energy (3 upgraded).
- Escape Route now Exhausts. The upgrade removes Exhaust.
- Venom Eclipse: the upgrade adds 3 Poison instead of Innate.
- More Block: Watch the Wind 3 → 4 and Empty Quiver 4 → 5.
- Perch Discipline is now called Patient Perch.

## Family cards

- Birthright: 12 damage (16 upgraded), with a bonus for each class. Knight: +3 per Discipline. Mage: +5 per Arcane Charge, and it never loses a charge or Overloads. Ranger: hits ALL enemies, +3 per other Attack this turn, up to 9.
- Challenge gains class lines. Knight: lose all Discipline for 5 damage per Discipline. Mage: lose all Arcane Charges for 5 damage per charge. Ranger: reset Hunter Rhythm for 7 damage per Attack it had counted; Challenge doesn't count toward Hunter Rhythm.
- Last Stand: 6 Block (was 9), with class lines. Knight: lose all Discipline for 3 Block each. Mage: lose all Arcane Charges for 3 Block each. Ranger: reset Hunter Rhythm for 4 Block per Attack it had counted.
- Family Motto (Knight): if you have no Discipline, gain 1 (was 3 Block).
- Clean Armor (Knight): gain 1 Discipline (was 3 Block).
- Heraldry: Knight gains 1 Discipline at the start of a turn without any. Mage gains a charge every other turn (was every turn).
- Heirloom Blade (Mage): doesn't lose an Arcane Charge or Overload (was draw 1).
- Banner Volley (Mage): its bonus per charge is no longer capped.
- Generations is Ethereal and costs 3. The upgrade removes Ethereal instead of lowering the cost.
- Tripwire: 5 Block (was 4).
- Ancestral Salvage costs 1 (was 2).

## Relics

- Triune Crest: the Knight gains 8 Block the first time Discipline is full. The Mage gains 1 Energy the first time they Overload.
- Family Charter: the Knight starts each combat with 1 Discipline.

## Presentation

- Spire Legacy powers have their own original icons, and the class tooltip shows your class icon.
- The class tooltip shows what your class mechanic will do next turn.
- Block powers such as Light Pack, Woven Incantation and Metallicize have their own icons instead of the Plating helmet, which suggested their Block decays.

## Fixes

- Antique no longer fails when the Common relic pool is empty; it grants the game's fallback relic instead.

## Cards kept for saved runs

- Cards that are no longer offered as rewards but still load from saves follow the new rules: Shield Wall, Valor, Measured Cut and Tactical Pause use Discipline. Deadeye, Running Shot and Trail Sense use Hunter Rhythm. Crippling Bolt deals 4 more damage to Vulnerable enemies. Conduit Lance, Arcane Refill and Mystic Echo use Overload.
