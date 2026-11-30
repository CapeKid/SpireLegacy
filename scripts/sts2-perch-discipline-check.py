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
icons = send('power-icons')
assert len(icons)>=54 and len({icon['key'] for icon in icons})==len(icons),icons
perch = next(icon for icon in icons if icon['key']=='retained_attack_energy')
assert perch['packedWidth']>0 and perch['bigWidth']>0,perch
for upgraded in (False, True):
    send('start', **{'class':'ranger','traits':[],'quick':True,'manorTier':0,'seed':'SPIRELEGACY-CARDS-52'})
    wait_for_play()
    result=send('power-engines',mode='perch',upgrade=upgraded)
    assert (result['cost'],result['skillEnergy'],result['attackEnergy'],result['followingEnergy'])==(1 if upgraded else 2,3,4,3),result
    print(f'Perch Discipline, upgraded={upgraded}: retained Skills grant no Energy, two retained Attacks grant one Energy once.',flush=True)
send('start', **{'class':'mage','traits':[],'quick':True,'manorTier':0,'seed':'SPIRELEGACY-CARDS-52'})
wait_for_play()
result=send('power-engines',mode='misc',upgrade=False)
assert result['retainedTurns']==2,result
send('abandon')
print('Tower Library permanent combat discounts verified.',flush=True)
