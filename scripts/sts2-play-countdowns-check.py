import json, os, sys, time
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'scripts'))
from oracle_protocol import call
profile = Path(sys.argv[1])
records = []
def send(command, **args):
    record = call(profile, dict(command=command, **args), timeout=90,
                  expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])
    records.append(record)
    (profile / 'play-countdown-receipts.json').write_text(json.dumps(records, indent=2), encoding='utf-8')
    assert record['response']['ok'], record
    return record['response']['result']
def start(cls):
    send('start', **{'class': cls, 'traits': [], 'quick': True, 'manorTier': 0, 'seed': 'CARD-ROLES'})
    for _ in range(150):
        if send('state')['phase'] == 'Play':
            return
        time.sleep(.1)
    raise TimeoutError('Run did not reach Play')
send('trait-speed', value=8)
start('mage')
for mode, upgraded in [('next-turn', False), ('burst-skills', True), ('stacked', True)]:
    send('rare-engines', card='mage_archmage_thesis', upgrade=upgraded, mode=mode)
    print('Thesis', mode, 'HUD countdown passed', flush=True)
send('power-engines', mode='third', upgrade=False)
print('Third Skill/Attack power HUD countdowns passed', flush=True)
send('abandon')
start('ranger')
result = send('power-rhythm', mode='multi', upgrade=False)
assert result['counts'] == [2, 1, 3, 2, 1, 3], result
print('Hunter Rhythm', result['counts'], 'HUD countdown passed', flush=True)
send('abandon')
