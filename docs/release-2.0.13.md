# 2.0.13 — Knight and Mage archetype rework

## Requirements

- Requires BaseLib 3.4.8. The Workshop dependency installs it for you.
- Supports Slay the Spire 2 v0.111 and the v0.114 public beta.

## Knight: Wounds

Wound cards now pay you back for the clutter they add.

- **Twin Cut** deals 4 damage twice (was 2 twice plus 2 Block) and shuffles a Wound into your draw pile. **Twin Cut+** deals 5 twice.
- **Heavy Harness** gives 13 Block (was 8) and shuffles 2 Wounds into your draw pile (was 1). **Heavy Harness+** gives 16 Block.
- **Iron Resolve** now draws 3 cards and shuffles a Wound into your draw pile (was 4 Block and 2 Vigor). **Iron Resolve+** draws 4.

## Knight: losing HP

Cards that cost HP now build on each other.

- **Executioner Axe** hits twice if you already lost HP from a card this turn (was double damage below half HP).
- **Bloodied Blade** deals 4 damage and costs 2 HP (was 7 damage and 3 HP). It deals 2 more damage for each time you lost HP from a card this combat, up to 6 times.
- **Bloodfire Mantle**: whenever you lose HP from a card, deal 4 damage to ALL enemies (6 upgraded). It no longer costs 1 HP each turn.

## Mage: Weak and Vulnerable

Mage's Poison cards now set up Weak and Vulnerable, and Soulfire pays them off.

- **Venom Rune** is now **Hex Rune**. It applies 1 Weak for each Skill played this turn, counting up to 3 Skills (was 2 Poison each). **Hex Rune+** deals 6 damage.
- **Toxic Cloud** is now **Withering Cloud**. It costs 1 (was 2) and applies 1 Vulnerable to ALL enemies, plus 1 more for each Arcane Charge, up to 2. **Withering Cloud+** applies 2 Vulnerable before Charges.
- **Soulfire** deals 8 more damage if the target is Weak or Vulnerable. It no longer applies Poison.
- **Geode Ward** now loses its retained Block bonus when played, like Crystal Seed.
