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
send('start', **{'class':'knight','traits':[],'quick':True,'manorTier':0,'seed':'SPIRELEGACY-CARDS-52'})
state = wait_for_play()
if sum(enemy['hp'] > 0 for enemy in state['enemies']) < 2:
    send('autoplay-start-fixture')
    state = wait_for_play()
assert sum(enemy['hp'] > 0 for enemy in state['enemies']) >= 2, state
# The two-enemy fixture can end a protected turn (1 Discipline); an unchecked Challenge spends it.
send('card-resolution', card='challenge', upgrade=False, mode='normal')

for upgraded in (False, True):
    send('card-resolution', card='knight_strike', upgrade=False, mode='normal')
    challenge = send('card-resolution', card='challenge', upgrade=upgraded, mode='normal')
    assert challenge['cost'] == 2 and challenge['pile'] == 'Discard', challenge
    assert challenge['damage'][0] == (13 if upgraded else 11) and not any(challenge['damage'][1:]), challenge
    enemies = send('state')['enemies']
    assert [amount(enemy, 'vulnerable_power') for enemy in enemies] == [2 + upgraded] + [0] * (len(enemies) - 1), enemies

    oil = send('card-resolution', card='ranger_serpent_oil', upgrade=upgraded, mode='normal')
    assert oil['cost'] == 2 and oil['pile'] == 'Exhaust', oil
    initial = 5  # upgrade adds Retain, not poison
    enemies = send('state')['enemies']
    assert [amount(enemy, 'poison_power') for enemy in enemies] == [2 * initial] + [0] * (len(enemies) - 1), enemies
    enemies = send('play', card='ranger_serpent_oil', upgrade=upgraded)['enemies']
    assert [amount(enemy, 'poison_power') for enemy in enemies] == [6 * initial] + [0] * (len(enemies) - 1), enemies

    send('card-resolution', card='knight_strike', upgrade=False, mode='normal')
    melee = send('card-resolution', card='knight_grand_melee', upgrade=upgraded, mode='normal')
    # 3.0.1: X cost, played at X = 3: 4 damage X+1 times (X+2 upgraded).
    assert melee['cost'] == 3 and melee['pile'] == 'Discard', melee
    assert len(melee['damage']) >= 2 and all(damage == (20 if upgraded else 16) for damage in melee['damage']), melee
    send('play', card='knight_guard', upgrade=False)
    primed = send('card-resolution', card='knight_grand_melee', upgrade=upgraded, mode='normal')
    # Since 2.0.18 Discipline grows only when a turn ends protected, so playing Guard alone adds no damage.
    assert primed['damage'] == melee['damage'], primed
    assert all(result['conserved'] and result['saveRoundTrip'] for result in (challenge, oil, melee, primed))
    print(f'Challenge, Serpent Oil and Grand Melee verified, upgraded={upgraded}', flush=True)

send('abandon')
