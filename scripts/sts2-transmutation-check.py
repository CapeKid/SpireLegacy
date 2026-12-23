import json
import os
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'scripts'))
from oracle_protocol import call

profile = Path(sys.argv[1])

def send(command, **args):
    response = call(profile, dict(command=command, **args), timeout=90,
                    expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])['response']
    assert response['ok'], response
    return response['result']

def wait_for_play():
    for _ in range(150):
        state = send('state')
        if state['phase'] == 'Play':
            return state
        time.sleep(.15)
    raise TimeoutError('Run did not reach Play')

def amount(enemy, power):
    return sum(p['amount'] for p in enemy['powers'] if p['id'].lower().endswith(power))

send('trait-speed', value=8)
send('start', **{'class':'mage','traits':[],'quick':True,'manorTier':0,'seed':'SPIRELEGACY-CARDS-52'})
wait_for_play()

def play(key, upgrade=False, limit=1, mode='normal'):
    return send('card-resolution', card=key, upgrade=upgrade, mode=mode, selectionLimit=limit)

def charges():
    return next(power['display'] for power in send('state')['powers'] if power['id'].endswith('P_CLASS'))

def spend_charges():
    # Charges carry over (2.0.22): a paid Strike spends one, or all three when it Overloads.
    for _ in range(4):
        if charges() == 0: return
        send('card-resolution', card='mage_strike', upgrade=False, mode='normal')
    raise AssertionError('Arcane Charges were not spent')

for upgrade in (False, True):
    cost = 0 if upgrade else 1
    for limit, mode in ((0,'normal'),(1,'normal'),(2,'normal'),(2,'empty')):
        spend_charges()
        exhausted = 0 if mode == 'empty' else limit
        result = play('mage_transmutation', upgrade, limit, mode)
        assert (result['cost'],result['energyDelta'],result['hand'],result['pile']) == (cost,exhausted-cost,0 if mode=='empty' else 3-exhausted,'Exhaust'),result
        assert result['conserved'] and result['saveRoundTrip'],result
        # Only Energy-paid Skills charge, so the free Transmutation+ adds none itself.
        assert charges() == (1 if exhausted else 0) + (1 if cost else 0),result
    result = play('meditate', upgrade)
    energy, draw = (2, 3) if upgrade else (1, 2)
    assert (result['cost'],result['energyDelta'],result['hand'],result['pile']) == (0,energy,3+draw,'Exhaust'),result
    print(f'Transmutation zero, one, two and no available fuel, plus Meditate, verified. Upgrade={upgrade}', flush=True)
send('abandon')
send('start', **{'class':'mage','traits':['cantattack'],'quick':False,'manorTier':0,'seed':'PACIFIST146-CALIBRATION','ascension':5})
# Reforge upgrades another hand card, so start with an upgraded starter to keep its Poison fixed.
pacifist = send('balance-pacifist-probe', card='mage_strike', upgraded=True)
assert pacifist['optionalFuelSafe'] and pacifist['guarded'],pacifist
print('Pacifist can use optional fuel while preserving its Poison starter.', flush=True)
send('abandon')
