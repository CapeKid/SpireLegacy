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
    # Executioner Axe (2 Energy + 2 HP) through a single draw and through the natural turn-start hand draw.
    send('start', **{'class': 'knight', 'traits': traits, 'quick': True, 'manorTier': 0, 'seed': 'OVERCOMPENSATION-AXE'})
    ready()
    tax = drawn - 1
    def check_hand(label):
        hand = send('trait-hand')
        for c in hand:
            if c['type'] == 'Attack' and not c['costsX'] and c['printed'] is not None:
                assert c['cost'] == c['printed'] + tax, (traits, label, c, hand)
        print(traits or 'control', label, [(c['key'], c['cost']) for c in hand], 'pass', flush=True)
        return hand
    check_hand('opening hand')
    redraw = send('trait-redraw', key='knight_executioner_axe')
    assert redraw['first'] == 2 + tax and redraw['repeatedDrawStable'], (traits, redraw)
    send('trait-stack', key='knight_executioner_axe')
    send('turn')
    ready(2)
    hand = check_hand('turn 2 hand with Executioner Axe')
    assert any(c['key'] == 'knight_executioner_axe' for c in hand), hand
    send('abandon')
print('Overcompensation check passed', flush=True)
