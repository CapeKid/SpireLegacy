"""Capture Ironclad and each Heir class from the same owned-game combat fixture."""
import json
import os
from pathlib import Path
import sys
import time

from oracle_protocol import call

profile = Path(sys.argv[1])


def send(command, **args):
    receipt = call(profile, dict(command=command, **args), timeout=90,
                   expected_hash=os.environ["HEIR_EXPECTED_DLL_SHA256"])
    response = receipt["response"]
    assert response["ok"], response
    return response["result"]


def ready():
    for _ in range(120):
        if send("state")["phase"] == "Play":
            return
        time.sleep(.15)
    raise TimeoutError("First fight did not become playable")


results = {}
for cls in ("ironclad", "knight", "ranger", "mage"):
    send("start", **{"class": cls, "quick": True, "traits": [], "manorTier": 0,
                     "seed": "CLASS-SIZE-COMPARISON"})
    send("enter", room="Monster")
    ready()
    poses = ["Idle", "Wounded", "Attack", "Cast", "PowerUp", "Hit"]
    if cls != "ironclad":
        poses += ["Victory"]
    # Victory is held until another action/room. Capture death last.
    results[cls] = {pose: send("animation-review", pose=pose) for pose in poses + ["Dead"]}
    (profile / "animation-review.json").write_text(json.dumps(results, indent=2), encoding="utf-8")
    if cls == "ironclad":
        continue

    review = results[cls]
    assert review["Wounded"][-1]["wounded"] > .9 and review["Idle"][-1]["wounded"] < .1, cls
    for trigger, pose in (("Attack", "attack"), ("Cast", "skill"), ("PowerUp", "power"), ("Hit", "hurt")):
        capture = review[trigger]
        assert len({frame["frame"] for frame in capture if frame["pose"] == pose}) >= 3, (cls, trigger)
        assert capture[-1]["pose"] == "idle" and capture[-1]["rig"], (cls, trigger)
    assert any(frame["projectile"] for frame in review["Attack"]) == (cls != "knight"), cls
    attack = review["Attack"]
    impact = next(frame["elapsed"] for frame in attack if frame["enemyHp"] < attack[0]["enemyHp"])
    if cls != "knight":
        assert next(frame["elapsed"] for frame in attack if frame["projectile"]) <= impact, (cls, attack)
    assert review["Victory"][-1]["pose"] == "victory" and not review["Victory"][-1]["rig"], cls
    defeated = review["Dead"]
    assert any(frame["ending"] for frame in defeated), cls
    assert all(frame["sprites"] == 1 and not frame["nativeVisible"] for frame in defeated), (cls, defeated)
    assert all(not frame["rig"] for frame in defeated if frame["pose"] == "dead"), cls
    assert defeated[-1]["pose"] == "dead" and defeated[-1]["frame"] >= 3, cls
    print(f"{cls}: actions settle to idle, victory holds, one actor through defeat", flush=True)

for room in ("RestSite", "Shop"):
    send("start", **{"class": "mage", "quick": False, "traits": [], "manorTier": 0,
                     "seed": "CLASS-SIZE-COMPARISON"})
    send("enter", room=room)
    send("abandon")
    time.sleep(1)
    ending, = send("ending-visual")
    sprite, = ending["sprites"]
    assert ending["visible"] and sprite["visible"] and not sprite["placeholderVisible"], ending
    assert sprite["classId"] == "mage" and sprite["pose"] == "dead", ending
    print(f"Mage {room}: one Heir visual on the defeat screen", flush=True)
