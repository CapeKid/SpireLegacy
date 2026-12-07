"""Native check that every retained-growth card grows, saves, resets, and that _reset cards spend growth on play."""
import json, sys, time
from pathlib import Path
from oracle_protocol import call

root = Path(__file__).resolve().parents[1]; profile = (root / sys.argv[1]).resolve(); tag = sys.argv[2]
assert profile.is_relative_to((root / 'private').resolve())
evidence = []

def send(command, **args):
    record = call(profile, dict(command=command, **args), timeout=180)
    evidence.append(record); reply = record['response']; assert reply['ok'], reply
    return reply['result']

def ready(turn=1):
    for _ in range(300):
        s = send('state')
        if s['phase'] == 'Play' and s['turn'] >= turn: return s
        time.sleep(.1)
    raise TimeoutError('combat')
def equilibrium(s): return sum(p['amount'] for p in s['powers'] if 'equilibrium' in p['id'].lower())

try:
    for upgrade in (False, True):
        send('start', **{'class': 'mage', 'traits': [], 'quick': True}); ready()
        pocket = send('play', card='mage_time_pocket', upgrade=upgrade)
        assert equilibrium(pocket) == 1, (upgrade, pocket)
        send('turn'); assert equilibrium(ready(2)) == 0, upgrade
    r = send('balance-retention')
    assert r['checks'] > 0 and r['saveRoundTrip'] and r['newCombatReset'] and r['upgradePreservesGrowth'], r
    send('abandon')
    print(f"{tag}: Time Pocket and Time Pocket+ retain 1 turn; {r['checks']} retained-growth checks; save round trip, new-combat reset, upgrade and play reset pass", flush=True)
finally:
    (root / 'private/sts2-evidence' / f'retain-reset-{tag}.json').write_text(json.dumps(evidence, indent=2), encoding='utf-8')
