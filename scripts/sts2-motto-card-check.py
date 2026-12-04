"""Family motto is flavor text on the Family Motto card, not a label under the combat banner."""
import json, os, sys, time
from pathlib import Path
from oracle_protocol import call

profile = Path(sys.argv[1])
records = []

def send(command, **args):
    record = call(profile, dict(command=command, **args), timeout=120,
                  expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])
    records.append(record)
    (profile/'motto-card-receipts.json').write_text(json.dumps(records, indent=2))
    assert record['response']['ok'], record
    return record['response']['result']

send('start', **{'class': 'knight', 'traits': [], 'quick': True, 'manorTier': 0, 'seed': 'MOTTO-CARD'})
for _ in range(150):
    if send('state')['phase'] == 'Play': break
    time.sleep(.1)
else:
    raise TimeoutError('Run did not reach Play')

quote = lambda m: '“' + m + '”'
r = send('motto-card', motto='Ever Onward, Kin & Kith!')
print(json.dumps(r, ensure_ascii=False), flush=True)
assert r['accepted'] and r['stored'] == 'Ever Onward, Kin & Kith!', r
for text in (r['run'], r['canonical']):
    assert text.rstrip().endswith(quote(r['stored'])), text
assert 'Block' in r['run'], r['run']                     # Knight line still present
assert r['visual'] and all(not a['mottoLabel'] for a in r['visual']), r['visual']

for bad in ['{Damage}', '[gold]x[/gold]']:   # braces, markup
    r = send('motto-card', motto=bad)
    assert not r['accepted'] and r['stored'] == 'Ever Onward, Kin & Kith!', (bad, r)

r = send('motto-card', motto='')
assert r['accepted'] and r['stored'] == '' and '“' not in r['run'] and '“' not in r['canonical'], r
send('abandon')
print('Family Motto card shows the written motto; banner has no motto label; markup is rejected.')
