# Steam Deck — Slay the Spire 2

For the current mod, follow the [StS2 installation guide](sts2-port.md#workshop-installation). Install Slay the Spire 2, BaseLib and the StS2 Spire Legacy Workshop item; no separate content installation or reader is required. Regular and public-beta are supported; co-op peers must use matching game and mod versions.

On character selection, choose The Heir, then press **Y**, or move down from its portrait and press **A**, to open Family Manor & Heir Lab. Use the **D-pad/left stick** to move, **A** to activate, **B** to return or close, and **LB/RB** to scroll. Hold a direction to repeat. The fixed **Close / Back (B)** button remains below the scrolling content. Labels and disabled controls are excluded from Manor navigation.

The family-name editor offers controller-selectable on-screen keys, Backspace, Clear text, Save and Cancel. External/Steam keyboards can also edit the focused field. Purchases are staged: selecting an upgrade spends nothing. Use **Review purchases**, then **Confirm and save**. Closing with staged upgrades offers Keep selecting or Discard and close. Ready co-op players and active climbs cannot purchase upgrades or select another heir.

Solo Manor browsing pauses the game and restores its previous pause state on close. Co-op browsing keeps networking and gameplay running. The modal closes when leaving its owning character-select/run screen. Family progression uses `SpireLegacy2/family.json` in the platform local application-data directory, or `HEIR_DATA_DIR`; old StS1 family files and caches use a different directory.

The [Manor audit](adversarial-manor.md) records native Windows controller-action checks on both branches, including a 1280×800/16:10 layout and two-peer networking. Synthetic actions and inspected screenshots do not certify physical Deck buttons, touch/keyboard switching or Linux/Proton transport; those remain device playtests under #110.

Use the current StS2 guide above; obsolete installation records have been removed.

## Moving a family between PC and Steam Deck

The game syncs its own run saves through Steam Cloud, but `family.json` is a mod file that Steam Cloud does not sync. To move a family to another device:

1. On the source device, close the game. Copy `SpireLegacy2/family.json`.
   - Windows: `%LOCALAPPDATA%\SpireLegacy2\family.json`.
   - Steam Deck (Linux build): `~/.local/share/SpireLegacy2/family.json`. Under Proton it is inside the game's compatdata prefix, at `steamapps/compatdata/2868840/pfx/drive_c/users/steamuser/AppData/Local/SpireLegacy2/family.json`.
2. On the target device, close the game. Put the copy in that device's `SpireLegacy2` folder, named `family-import.json`.
3. Start the game. The Manor shows the result:
   - **Imported:** the copied family replaces the local one. The local family is first saved to `SpireLegacy2/backups/family-<UTC time>.json`, and the import file is renamed `family-import.json.imported-<UTC time>`.
   - **Waiting:** this device has an unfinished run of a different heir. Finish or abandon it, then restart. Nothing changes until then, so a local run is never orphaned. Bringing the same run from the other device is fine: the game's run save travels through Steam Cloud.
   - **Rejected:** the file is not a valid family save. It is renamed `family-import.json.rejected-<UTC time>` and the family is unchanged.

The import always wins. Families are not merged, so if both devices have newer progress, choose the one to keep. The other stays recoverable under `backups/`: copy it back as `family-import.json` to restore it.
