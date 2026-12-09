"""Scaling Attacks must show the damage their next hit deals, like native calculated-damage cards."""
import json, os, sys, time
from pathlib import Path
from oracle_protocol import call

profile = Path(sys.argv[1])
records = []

def send(command, **args):
    record = call(profile, dict(command=command, **args), timeout=120,
                  expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])
    records.append(record)
    (profile/'damage-preview-receipts.json').write_text(json.dumps(records, indent=2))
    assert record['response']['ok'], record
    return record['response']['result']

root = Path(__file__).resolve().parents[1]
rows = json.loads((root/'sheets'/'cards.json').read_text(encoding='utf-8'))
scaling = {'block_damage', 'chain_damage', 'chain_volley', 'power_damage', 'exhaust_damage', 'arcane_aftershock', 'charge_burst',
           'full_charge_bonus', 'skill_damage', 'guard_bonus', 'execute', 'rhythm_bonus', 'full_hp_bonus', 'marked_bonus',
           'hex_bonus', 'blood_double', 'blood_scaling'}
owners = {'nova': 'mage', 'snipe': 'ranger', 'lineage_strike': 'knight'}
cases = {}
for row in rows:
    if row.get('special') in scaling:
        cls = owners.get(row['id'], row['id'].split('_')[0])
        cases.setdefault(cls, []).append(row['id'])
send('trait-speed', value=8)
wrong = []
for cls, keys in cases.items():
    for up in [False, True]:
        send('start', **{'class': cls, 'traits': [], 'quick': True, 'manorTier': 0, 'seed': 'DAMAGE-PREVIEW'})
        for _ in range(150):
            if send('state')['phase'] == 'Play': break
            time.sleep(.1)
        else:
            raise TimeoutError('Run did not reach Play')
        for key in keys:
            r = send('damage-preview', card=key, upgrade=up)
            ok = r['shown'] == r['perHit']
            print(('ok   ' if ok else 'WRONG'), cls, up, key, r['special'], 'shown', r['shown'], 'per hit', r['perHit'], 'x', r['hits'], flush=True)
            if not ok: wrong.append((key, up, r['shown'], r['perHit']))
            # Variable hit counts show a native-style "(Hits N times)" line in combat.
            line = '(Hits %d time%s)' % (r['hits'], '' if r['hits'] == 1 else 's')
            if (r['special'] == 'chain_volley') != (line in r['text']) or (r['special'] == 'chain_volley' and r['hits'] != 2):
                wrong.append((key, up, 'hits line', r['hits'], r['text']))
        send('abandon')
assert not wrong, wrong

print('All scaling Attacks preview the damage they deal; Arrow Cascade shows its hit count.')
