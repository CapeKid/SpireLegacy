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
for upgraded in (False, True):
    hourglass = send('expansion-play', card='mage_hourglass', upgrade=upgraded)
    assert hourglass['cost'] == 0 and hourglass['pile'] == 'Exhaust', hourglass
    assert hourglass['costsBefore'][0] == 3, hourglass
    kept = len(hourglass['costsBefore'])  # The upgrade draws one more card.
    assert hourglass['costsAfter'][:kept] == [1] + hourglass['costsBefore'][1:] and len(hourglass['costsAfter']) == kept + upgraded, hourglass
    assert hourglass['saveRoundTrip'], hourglass
    send('enter', room='Monster')
    wait_for_play()
    remedy = send('expansion-play', card='ranger_forest_remedy', upgrade=upgraded)
    assert (remedy['cost'], remedy['blockChange'], remedy['hpChange'], remedy['pile']) == (1, 9 if upgraded else 6, 4, 'Exhaust'), remedy
    assert all(not power['id'].endswith('WEAK_POWER') for power in remedy['powers']), remedy
    scouting = send('card-resolution', card='ranger_scouting', upgrade=upgraded, mode='normal')
    assert (scouting['cost'], scouting['hand'], scouting['pile']) == (1, 4, 'Discard'), scouting
    assert scouting['saveRoundTrip'] and scouting['conserved'], scouting
    print(f'Effects verified, upgraded={upgraded}', flush=True)
    send('enter', room='Monster')
    wait_for_play()
send('abandon')
