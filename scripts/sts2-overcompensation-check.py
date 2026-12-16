"""Overcompensation (manacostanddamageup) adds 1 Energy to each fixed-cost Attack once per turn.

The tax was applied only when an Attack was drawn, so a Retain Attack such as Stored Ember kept
its normal cost on later turns. It is now also applied at turn start to Attacks still in hand.
"""
import json, os, sys, time
from pathlib import Path
from oracle_protocol import call
profile = Path(sys.argv[1])
records = []
def send(command, **args):
    record = call(profile, dict(command=command, **args), timeout=90, expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])
    records.append(record)
    (profile/'overcompensation-receipts.json').write_text(json.dumps(records, indent=2), encoding='utf-8')
    response = record['response']
    assert response['ok'], response
    return response['result']
def ready(turn=1):
    for _ in range(300):
        state = send('state')
        if state['phase'] == 'Play' and state['turn'] >= turn:
            return state
        time.sleep(.15)
    raise TimeoutError(f'Turn {turn} did not become playable')
send('trait-speed', value=8)
for traits, drawn, retained in [(['manacostanddamageup'], 2, 2), ([], 1, 1)]:
    send('start', **{'class': 'mage', 'traits': traits, 'quick': True, 'manorTier': 0, 'seed': 'OVERCOMPENSATION-CHECK'})
    ready()
    redraw = send('trait-redraw')
    assert redraw['first'] == drawn and redraw['repeatedDrawStable'], (traits, redraw)
    kept = send('trait-retained')
    assert kept == {'cost': 1, 'pile': 'Hand'}, (traits, kept)
    send('turn')
    ready(2)
    kept = send('trait-retained', reuse=True)
    assert kept == {'cost': retained, 'pile': 'Hand'}, (traits, kept)
    print(traits or 'control', 'drawn', drawn, 'retained', retained, 'pass', flush=True)
    send('abandon')
print('Overcompensation check passed', flush=True)
