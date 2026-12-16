"""Check visible selection scenes and the authored animation's loop on the owned game."""
import sys
import time
from pathlib import Path
from PIL import Image, ImageStat

from oracle_protocol import call

profile = Path(sys.argv[1])


def send(command, **args):
    reply = call(profile, {"command": command, **args}, timeout=90)["response"]
    assert reply["ok"], reply
    return reply["result"]


result = send("selection-motion")
assert result["modes"]["standard"] and result["fallback"], result
assert all(result["modes"].values()) and result["moving"] > 300 and result["loop"] == 0, result
with Image.open(profile / "heir-selection.png") as screenshot:
    assert ImageStat.Stat(screenshot.convert("L")).mean[0] > 25, "Selection screen is still fading"
print(result, flush=True)
for blitz in (False, True) if "blitz" in result["modes"] else (False,):
    reveal = send("random-embark", blitz=blitz, heir=True, unseeded=False, stuck=False)
    assert reveal["heir"] and reveal["revealed"], reveal
    print(reveal, flush=True)
    if blitz:
        # This suite checks the revealed selector art. The Blitz run itself starts
        # after the reveal and is outside the selection-screen fixture.
        continue
    for _ in range(60):
        if send("state")["room"] is not None:
            break
        time.sleep(.25)
    else:
        raise TimeoutError("The Random run did not finish entering its first room")
    time.sleep(.75)
    send("abandon")
