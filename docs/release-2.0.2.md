# 2.0.2 — Main-menu Abandon pays crowns

## Requirements

- Requires BaseLib 3.4.8. The Workshop dependency installs it for you.
- Supports Slay the Spire 2 v0.111 and the v0.114 public beta.

## Fixes

- **Abandon from the main menu** now settles the climb and pays the same crowns as abandoning during the run. Previously the save was deleted without settling, so the family kept a stuck active climb and earned nothing.
- A climb quit before the game first saves it (before the first fight, event or map move) still has no save to settle from. Use **Clear stuck run** in the Manor if that happens.
