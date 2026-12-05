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
print(json.dumps(r), flush=True)
assert r['accepted'] and r['stored'] == 'Ever Onward, Kin & Kith!', r
for text in (r['run'], r['canonical']):
    assert text.rstrip().endswith(quote(r['stored'])), text
assert 'Block' in r['run'], r['run']                     # Knight line still present
assert r['visual'] and all(not a['mottoLabel'] for a in r['visual']), r['visual']

for bad in ['{Damage}', '[gold]x[/gold]']:   # braces, markup
    r = send('motto-card', motto=bad)
    assert not r['accepted'] and r['stored'] == 'Ever Onward, Kin & Kith!', (bad, r)

# Pre-2.0.6 earned mottos were saved as English preset text and still display translated.
r = send('motto-card', motto='Unbroken Oath')
assert r['accepted'] and r['canonical'].rstrip().endswith(quote('Unbroken Oath')), r
language = send('localization')['Language']
try:
    send('localization', language='zhs')
    r = send('motto-card', motto='Unbroken Oath')
    assert r['stored'] == 'Unbroken Oath' and r['canonical'].rstrip().endswith(quote('不破誓约')), r
    r = send('motto-card', motto='Ever Onward')
    assert r['canonical'].rstrip().endswith(quote('Ever Onward')), r   # written mottos are never translated
finally:
    send('localization', language=language)

r = send('motto-card', motto='')
assert r['accepted'] and r['stored'] == '' and '“' not in r['run'] and '“' not in r['canonical'], r
v=send('visual');assert v and all(a['reactions']==0 and a['emblemArt'] and not a['emblemText'] for a in v),v
shot=send('screenshot');assert shot['error']=='Ok',shot;import shutil;shutil.copy(shot['path'],profile/'banner-art.png')
for card in ['knight_banner_charge','banner_volley','knight_crimson_banner']:send('play',card=card)
v=send('visual');print(json.dumps(v),flush=True);assert v[0]['reactions']==3,v
send('abandon')
print('Family Motto card shows the written motto; old preset mottos translate in zhs; banner has no motto label; markup is rejected; banner cards wave the banner.')
