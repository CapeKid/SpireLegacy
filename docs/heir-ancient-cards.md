# Heir Ancient cards

Each class has two Ancient cards, outside its ordinary Common, Uncommon and Rare reward pool. Dusty Tome uses the game's native selection, upgraded-card preview and deck acquisition. No Ancient card replaces an ordinary reward slot. Dusty Tome intentionally previews and grants its selected card upgraded, just as it does for native characters; the starting deck does not cause this upgrade. See [the native parity investigation](ancient-tome-parity.md).

Every Heir Ancient is a Power that changes a class rule and carries a drawback, like the native Ancients Corruption and Wraith Form. Upgrading lowers the cost by 1.

| Class | Card | Cost | Rule | Drawback |
|---|---|---|---|---|
| Knight | Unbroken Vow | 2 (1) | Counterguard is never spent. | At the end of your turn, if you played no Skills this turn, lose 3 HP. |
| Knight | Ember Oath | 2 (1) | Whenever you Exhaust a card during your turn, gain 1 Energy, up to twice per turn. | At the end of your turn, Exhaust the top card of your draw pile. This gives no Energy. |
| Mage | Unbound Codex | 2 (1) | Arcane Flow can draw on every Attack, not just once per turn. | At the end of your turn, discard any cards you would Retain. |
| Mage | Echoing Tome | 3 (2) | The first Skill you play each turn is played twice. | That Skill costs 1 more, so it always spends Energy and grants an Arcane Charge. |
| Ranger | Endless Hunt | 2 (1) | Hunter Rhythm triggers every second Attack instead of every third. | At the end of your turn, discard any cards you would Retain. |
| Ranger | Quiver of Ages | 2 (1) | At the end of your turn, Retain all Attacks in your hand. Retained Attacks cost 1 less that turn. | Draw 1 fewer card each turn. |

Hunter Rhythm counts only Attacks the Ranger spends Energy on, so a 1-cost Attack that Quiver of Ages reduces to 0 does not advance it. Family Motto still counts.

Related ordinary cards: Heraldry (Ranger) starts each turn with one Attack counted toward Hunter Rhythm, so with Endless Hunt the first Attack each turn triggers it. Measured Breath offers no choice while Unbound Codex or Endless Hunt is active, and these two also discard cards that Quiver of Ages or Equilibrium would keep.

The six previous Ancients (Kingbreaker, Royal Arsenal, Arcane Conductor, Elixir of Life, Ancient Canopy and Perfect Escape) are Rare again. They stay registered outside the reward pools, so saved decks that contain them still load. All historical cards remain registered. Ordinary reward counts remain 82 per class on regular and 85 per class on public-beta.

Each Ancient has its own original illustration.

Verification runs `scripts/sts2-ancient-check.py` and `scripts/sts2-tome-parity-check.py` against isolated, owned-game profiles on both branches. It checks native Dusty Tome choices and acquisition, all six cards' paid base/upgraded plays, save round-trips, card-table cleanup, and each Ancient's rule and drawback through real plays and turn ends. Physical Steam Deck playtesting remains a separate acceptance check.
