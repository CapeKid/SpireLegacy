# Family Chronicle

Open **Family Manor & Heir Lab**, then **Family Chronicle**. Use D-pad/left stick to choose an unlocked entry, A to read, B to return, and LB/RB to scroll. Locked entries show their requirement and reward, without pretending to be selectable. Unread stories are marked NEW. Read status persists separately from unlock status: reading is optional and never spends crowns.

Nine original stories follow the family: its founding, first completed climb, first confirmed manor repair, a lesson from each class, and an epilogue for each class victory. Finish a Knight, Mage or Ranger climb that reached floor 6 or higher to record that class's lesson. Death and abandonment count; unfinished/resumed climbs do not award it early. All three lessons unlock relics for every heir in that family, starting with the next climb:

| Lesson | Added Uncommon relic | Effect |
|---|---|---|
| Knight | Guardian Knot | The first time you fully Block an enemy hit each combat, deal that hit's damage back to the enemy. |
| Mage | Scholar Bookmark | The last card you play each combat is added to your opening hand next combat. |
| Ranger | Trail Compass | If the first card you play each turn is an Attack, gain 2 Strength this turn. If it is a Skill, gain 2 Dexterity this turn. |

These relics can appear in rewards and shops. Each has an original packaged icon and selection outline. Pacifist heirs can find all three.

A class victory unlocks the corresponding story.

Chronicle entries also unlock banner heraldry. The Knight, Mage and Ranger lessons unlock the Guardian Knot, Quill and Compass emblems; the Knight, Mage and Ranger victories unlock Oath Crimson, Archive Violet and Trail Teal. Each entry's reward text names its heraldry. Choose them under **Change banner color** and **Change banner emblem** in the manor; co-op peers see each heir's frozen choice.

Family mottos are not Chronicle rewards: write any motto under **Write family motto** in the manor (letters, numbers and simple punctuation, up to 40 characters). It appears as flavor text on your Family Motto card; in co-op each peer's card shows that peer's frozen motto. Save an empty motto to clear it. Mottos grant no combat stats or crown bonus.

Progress is additive in the existing `family.json`, alongside purchased upgrades and run snapshots. Repeated settlement cannot duplicate class records/unlocks. Existing families retain all crowns, names, offers and manor levels; generation and purchased upgrades recover the first-return/restoration entries. Old saves do not identify past heirs' classes or victories, so those feats begin recording now. No victories are invented. An old unfinished run keeps its old relic pool. Every new run snapshots its eligible Chronicle relics; save/resume uses that snapshot even if the family file later gains a milestone. Progress and read flags use the existing atomic save/backup mechanism.

BaseLib **3.4.7** explicitly skips custom-character unlock, boss and elite epoch checks in `Patches/Compatibility/UnknownCharacterPatches.cs`, with a TODO for custom epochs. Its localization model registry also notes that EpochModel is not an AbstractModel. This version offers no supported custom Timeline content-registration route. The Chronicle therefore uses its own family-local screen and counters; no native character's Timeline epoch is overwritten or unlocked.

Core regression checks cover threshold boundaries, death/victory distinctions, duplicated outcomes, truthful legacy migration, confirmed purchases, read and motto persistence and frozen run eligibility. `scripts/sts2-chronicle-check.py regular` (or `beta`) exercises locked/unlocked native bags, reward/shop generation, acquisition, bounded effects and saved claims, native save/resume, and actual manor controller actions in isolated owned-game profiles. Physical Steam Deck readability and controls remain acceptance checks on the device; the PC lab verifies the same action routes.
