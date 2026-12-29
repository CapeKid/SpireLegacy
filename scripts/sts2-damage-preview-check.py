"""Scaling Attacks must show the damage their next hit deals, like native calculated-damage cards."""
import json, os, re, sys, time
from pathlib import Path
from obtainable import obtainable_ids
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
live = obtainable_ids()
rows = [r for r in json.loads((root/'sheets'/'cards.json').read_text(encoding='utf-8')) if r['id'] in live]
scaling = {'block_damage', 'chain_damage', 'chain_volley', 'power_damage', 'exhaust_damage', 'arcane_aftershock', 'charge_burst',
           'full_charge_bonus', 'skill_damage', 'guard_bonus', 'execute', 'rhythm_bonus', 'full_hp_bonus', 'marked_bonus',
           'hex_bonus', 'blood_double', 'blood_scaling', 'grudge_repeat', 'unhurt_bonus', 'first_card_bonus', 'charged_damage', 'overload_memory', 'skill_memory', 'rhythm_memory', 'discipline_damage', 'discipline_cashout'}
# These read the target, so only the aimed preview can include them.
targeted = {'execute', 'royal_execute', 'full_hp_bonus', 'vulnerable_bonus', 'hex_bonus', 'marked_bonus', 'grudge_repeat'}
owners = {'nova': 'mage', 'snipe': 'ranger', 'lineage_strike': 'knight', 'inherited_grudge': 'ranger', 'challenge': 'knight'}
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
            # The in-hand number (no target) must already include target-independent bonuses such as Discipline.
            if r['special'] not in targeted and r['hand'] != r['shown']: wrong.append((key, up, 'hand preview', r['hand'], r['shown']))
            # Variable hit counts show a native-style "(Hits N times)" line in combat.
            line = '(Hits %d time%s)' % (r['hits'], '' if r['hits'] == 1 else 's')
            live = r['special'] in ('chain_volley', 'blood_double')
            if live != (line in r['text']) or (live and r['hits'] != 2):
                wrong.append((key, up, 'hits line', r['hits'], r['text']))
            # Finishing Flurry shows how many Attacks came before it.
            if (r['special'] == 'chain_damage') != ('(Other Attacks this turn: 2)' in r['text']): wrong.append((key, up, 'attack count', r['text']))
            # Gold border only for a ready bonus hit (#239), including a ready Hunter Rhythm bonus or a ready Overload (3 charges). Grudge's aimed border follows the target: only the marked first enemy.
            conditional = r['special'] in ('blood_double', 'grudge_repeat', 'rhythm_bonus', 'rhythm_hits', 'full_charge_bonus', 'unhurt_bonus', 'first_card_bonus', 'charged_damage')
            aimed = [i == 0 for i in range(len(r['aimedGlow']))] if r['special'] == 'grudge_repeat' else [conditional] * len(r['aimedGlow'])
            if r['glow'] != conditional or r['aimedGlow'] != aimed: wrong.append((key, up, 'glow', r['glow'], r['aimedGlow']))
            # Executioner Axe before any card HP loss: one hit, and its own HP loss does not prime this play (#219).
            if r['special'] == 'blood_double':
                r = send('damage-preview', card=key, upgrade=up, primed=False)
                print(('ok   ' if r['hits'] == 1 and '(Hits 1 time)' in r['text'] and r['shown'] == r['perHit'] else 'WRONG'), cls, up, key, 'unprimed x', r['hits'], flush=True)
                if r['hits'] != 1 or '(Hits 1 time)' not in r['text'] or r['shown'] != r['perHit']: wrong.append((key, up, 'unprimed', r))
            # Patient Riposte and Ambush are ready by default, so they have no unprimed state here.
            if conditional and r['special'] not in ('unhurt_bonus', 'first_card_bonus'):
                r = send('damage-preview', card=key, upgrade=up, primed=False)
                print(('ok   ' if not r['glow'] and not any(r['aimedGlow']) else 'WRONG'), cls, up, key, 'unprimed glow', r['glow'], r['aimedGlow'], flush=True)
                if r['glow'] or any(r['aimedGlow']): wrong.append((key, up, 'unprimed glow', r['glow'], r['aimedGlow']))
        if cls == 'knight':
            # Discipline adds 1 damage per hit; a plain Strike shows it in hand before any target is chosen.
            plain = send('damage-preview', card='knight_strike', upgrade=up, primed=False)
            r = send('damage-preview', card='knight_strike', upgrade=up, primed=False, discipline=2)
            ok = r['hand'] == r['shown'] == r['perHit'] == plain['perHit'] + 2
            print(('ok   ' if ok else 'WRONG'), 'knight', up, 'strike with 2 Discipline hand', r['hand'], 'aimed', r['shown'], 'per hit', r['perHit'], flush=True)
            if not ok: wrong.append(('knight_strike', up, 'discipline', plain, r))
        if cls == 'mage':
            # Withering Cloud shows the total Vulnerable it applies: base 1 plus charges, capped at 2 extra (#219).
            base = None
            for charges in [0, 1, 2, 3]:
                r = send('vulnerable-preview', upgrade=up, charges=charges)
                m = re.search(r'\(Applies (\d+) Vulnerable\)', r['text'])
                total = int(m.group(1)) if m else None
                base = total if charges == 0 else base
                ok = m is not None and all(a == total for a in r['applied']) and base is not None and total == base + min(2, charges)
                print(('ok   ' if ok else 'WRONG'), 'mage', up, 'withering cloud charges', charges, r['applied'], flush=True)
                if not ok: wrong.append(('mage_toxic_cloud', up, charges, r))
        send('abandon')
assert not wrong, wrong

print('All scaling Attacks preview the damage they deal; live hit counts and Withering Cloud Vulnerable match paid plays.')
