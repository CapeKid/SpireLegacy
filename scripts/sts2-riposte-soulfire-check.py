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

def start(cls):
    send('start', **{'class':cls,'traits':[],'quick':True,'manorTier':0,'seed':'SPIRELEGACY-CARDS-52'})
    wait_for_play()

def play(card, upgraded, mode='normal'):
    result = send('card-resolution', card=card, upgrade=upgraded, mode=mode)
    assert result['cost'] == 2 and result['saveRoundTrip'] and result['conserved'], result
    assert not any(result['damage'][1:]), result
    return result

def check_soulfire(upgraded, hexed):
    base = 15 if upgraded else 13
    expected = base + 8 if hexed else base  # 2.0.13: +8 if the target is Weak or Vulnerable
    result = play('mage_soulfire', upgraded, 'hexed' if hexed else 'normal')
    assert (result['damage'][0], result['pile'], result['hand']) == (expected, 'Discard', 3), (expected, result)
    enemies = [enemy for enemy in send('state')['enemies'] if enemy['hp'] > 0]
    assert all(amount(enemy, 'poison_power') == 0 for enemy in enemies), enemies

send('trait-speed', value=8)
for upgraded in (False, True):
    if upgraded: send('abandon')
    start('mage')
    check_soulfire(upgraded, False)
    check_soulfire(upgraded, True)
    print(f'Soulfire plain and Weak-target bonus verified, upgraded={upgraded}', flush=True)

for upgraded in (False, True):
    send('abandon')
    start('knight')
    send('card-resolution', card='knight_strike', upgrade=False, mode='normal')
    result = play('knight_patient_riposte', upgraded)
    assert result['damage'][0] == (12 if upgraded else 10), result
    retention = send('card-flush', card='knight_patient_riposte', upgrade=upgraded)
    # Retain growth was replaced by guard_bonus; Retaining must no longer grow it.
    assert (retention['growth'], retention['deckGrowth'], retention['pile']) == (0, 0, 'Hand'), retention
    send('enter', room='Monster')
    wait_for_play()
    assert send('card-flush-next', card='knight_patient_riposte')['reset']
    print(f'Patient Riposte base damage, no Retain growth, and next-combat reset verified, upgraded={upgraded}', flush=True)

send('abandon')
