# 2.0.9 — Stuck run recovery

## Requirements

- Requires BaseLib 3.4.8. The Workshop dependency installs it for you.
- Supports Slay the Spire 2 v0.111 and the v0.114 public beta.

## Manor

- **Clear stuck run** now works for co-op climbs. A co-op player whose host never resumed or abandoned the climb could not start another one. Clearing keeps all crowns and upgrades, and if the host resumes that climb later, rejoining restores it.
- When a saved co-op climb still exists, the manor now points you to Multiplayer on the main menu to continue or abandon it.
- The manor asks you to leave the co-op lobby before clearing an old run record.

## Fixes

- The manor's advice for a saved solo climb now says that Abandon on the main menu works even if the climb can no longer be continued.
