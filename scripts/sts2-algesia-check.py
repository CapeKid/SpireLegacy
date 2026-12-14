"""Algesia (noimmunitywindow) adds HP loss to powered hits on every branch.

v0.115 added a DamagePreviewTiming parameter to ModifyHpLostAfterOsty, so a direct override
compiled against regular silently stops applying there. BloodlineHpLostHook binds either shape.
"""
import json, os, sys, time
from pathlib import Path
from oracle_protocol import call
profile = Path(sys.argv[1])
records = []
def send(command, **args):
    record = call(profile, dict(command=command, **args), timeout=90, expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])
    records.append(record)
    (profile/'algesia-receipts.json').write_text(json.dumps(records, indent=2), encoding='utf-8')
    response = record['response']
    assert response['ok'], response
    return response['result']
def ready():
    for _ in range(100):
        state = send('state')
        if state['phase'] == 'Play':
            return state
        time.sleep(.15)
    raise TimeoutError('First fight did not become playable')
send('trait-speed', value=8)
for traits, powered, unpowered in [(['noimmunitywindow'], 4, 2), ([], 2, 2)]:
    send('start', **{'class': 'knight', 'traits': traits, 'quick': True, 'manorTier': 0, 'seed': 'ALGESIA-CHECK'})
    state = ready()
    assert state['block'] == 0, state
    hit = send('trait-hit', amount=2)
    assert hit['hp'] == state['hp'] - powered, (traits, state['hp'], hit)
    raw = send('trait-hit', amount=2, unpowered=True)
    assert raw['hp'] == hit['hp'] - unpowered, (traits, hit['hp'], raw)
    print(traits or 'control', 'powered', powered, 'unpowered', unpowered, 'pass', flush=True)
    send('abandon')
print('Algesia check passed', flush=True)
