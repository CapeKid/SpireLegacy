"""Check the rendered Heir and attack travel when switching Kaiser Crab arms."""
import os
import sys
import time
from pathlib import Path

from oracle_protocol import call

profile = Path(sys.argv[1])


def send(command, **args):
    record = call(profile, dict(command=command, **args), timeout=90,
                  expected_hash=os.environ["HEIR_EXPECTED_DLL_SHA256"])
    reply = record["response"]
    assert reply["ok"], reply
    return reply["result"]


def ready():
    deadline = time.monotonic() + 45
    while time.monotonic() < deadline:
        if send("state")["phase"] == "Play":
            return
        time.sleep(.15)
    raise TimeoutError("Crab fight did not become playable")


send("presentation-prepare")
for cls in ("knight", "mage", "ranger"):
    send("start", **{"class": cls, "quick": True, "traits": [], "manorTier": 0,
                     "seed": "HEIR-CRAB-FACING"})
    send("presentation-crab")
    ready()
    for side, direction in (("Left", -1), ("Right", 1), ("Left", -1)):
        actor, = send("visual")
        previous_attacks = actor["events"].count("attack")
        attack = send("presentation-paid", card=cls + "_strike", upgrade=False, left=direction < 0)
        assert attack["accepted"] and attack["energySpent"] == attack["cost"], attack
        assert attack["targetSide"] == side and attack["after"]["facing"] == side, (cls, side, attack["after"])
        poses = [frame for frame in attack["samples"] if frame["pose"] == "attack"
                 and frame["events"].count("attack") > previous_attacks]
        assert poses and all(frame["spriteX"] * direction > 0 for frame in poses), (cls, side, poses)
        assert max(frame["positionX"] * direction for frame in poses) > 20, (cls, side, poses)
        assert attack["after"]["spriteX"] * direction > 0, (cls, side, attack["after"])
    print(cls, "faced and lunged toward the left, right, then left arm", flush=True)
