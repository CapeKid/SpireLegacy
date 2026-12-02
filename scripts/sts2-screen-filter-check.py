"""Colorblind and Nostalgic recolor the whole rendered frame, and the filter leaves with the run."""
import json, os, shutil, sys, time
from pathlib import Path
from oracle_protocol import call

root = Path(__file__).resolve().parents[1]
profile = Path(sys.argv[1])
tag = sys.argv[2] if len(sys.argv) > 2 else 'lab'
records = []

def send(command, **args):
    record = call(profile, dict(command=command, **args), timeout=120,
                  expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])
    records.append(record)
    (profile/'screen-filter-receipts.json').write_text(json.dumps(records, indent=2))
    assert record['response']['ok'], record
    return record['response']['result']

def ready():
    for _ in range(150):
        if send('state')['phase'] == 'Play': return
        time.sleep(.1)
    raise TimeoutError('combat')

def settle():
    time.sleep(.4)
    return send('screen-filter')

evidence = root/'private'/'sts2-evidence'
evidence.mkdir(parents=True, exist_ok=True)
results = {}
for traits, mode in [(['nocolor'], 'gray'), (['oldyellowtint'], 'sepia'), (['nocolor', 'oldyellowtint'], 'sepia'), ([], 'none')]:
    send('start', **{'class': 'mage', 'traits': traits, 'quick': True, 'seed': 'SCREEN-FILTER'}); ready()
    look = settle()
    assert look['mode'] == mode and look['attached'] == (mode != 'none') and look['samples'] > 100, (traits, look)
    if mode == 'gray': assert look['maxChroma'] < .03, look
    if mode == 'sepia': assert look['sepiaOrdered'] and look['maxChroma'] > .05, look
    if mode == 'none': assert look['maxChroma'] > .2, look  # the unfiltered combat screen has color
    if mode != 'none':
        send('enter', room='Shop'); shop = settle()
        assert shop['mode'] == mode and shop['attached'], shop
        if mode == 'gray': assert shop['maxChroma'] < .03, shop
        shutil.copy2(send('screenshot')['path'], evidence/f'screen-filter-{tag}-{"-".join(traits)}.png')
    send('abandon'); send('main-menu'); gone = settle()
    assert gone['mode'] == 'none' and not gone['attached'], gone
    results['+'.join(traits) or 'none'] = look['maxChroma']
print(f'{tag}: screen filter gray/sepia over combat and shop, removed on abandon; chroma {results}')
