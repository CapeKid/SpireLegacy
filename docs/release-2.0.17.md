# 2.0.17 — Combat animation and co-op polish

## Requirements

- Requires BaseLib 3.4.8. The Workshop dependency installs it for you.
- Supports Slay the Spire 2 v0.111, v0.114 and v0.115.

## Animation

- The character select screen animates the Heir, and its background fits the visible selector.
- All three classes use a skeletal rig for idle, so they breathe and their capes move.
- Attacks, skills, power-ups, hits, victories and deaths have smoother, redrawn poses. The Knight's sword lands on its deepest lunge, and the Ranger's arrows and the Mage's bolts are larger, easier to see and fly toward the target. Their damage now lands when the shot arrives.
- At low HP the Heir leans forward and eases into and out of that stance around actions.
- Each class celebrates with its own victory pose and keeps moving afterwards.
- The Manor cast art has been redrawn.

## Co-op

- The Heir has its own end-turn ping and event lines for death prevention, in every language.
- The teammate card-count icon uses the Heir's class color.

## Fixes

- Heir runs no longer count toward the base game's "every character" unlocks (Daily, Dread and Orobas).
- Overcompensation now also raises the cost of Attacks kept in hand by Retain, such as Stored Ember, each turn.
- Upgraded bonus amounts, such as Counter Lunge's extra damage when you have Block, now show in green.
- The base character's body no longer shows through the Heir when Phobia mode is on.
- Faster startup.
