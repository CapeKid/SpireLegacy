"""Check visible selection scenes and the authored animation's loop on the owned game."""
import sys
import shutil
import time
from pathlib import Path

from oracle_protocol import call

profile = Path(sys.argv[1])


def send(command, **args):
    reply = call(profile, {"command": command, **args}, timeout=90)["response"]
    assert reply["ok"], reply
    return reply["result"]


result = send("selection-motion")
assert result["modes"]["standard"] and result["fallback"], result
assert all(result["modes"].values()) and result["moving"] > 300 and result["loop"] == 0, result
print(result, flush=True)
for blitz in (False, True) if "blitz" in result["modes"] else (False,):
    reveal = send("random-embark", blitz=blitz, heir=True, unseeded=False, stuck=False)
    assert reveal["heir"] and reveal["revealed"], reveal
    print(reveal, flush=True)
    send("abandon")

send("select")
time.sleep(.75)
screenshot = send("screenshot")
assert screenshot["error"] == "Ok", screenshot
shutil.copyfile(screenshot["path"], profile / "heir-selection.png")
