"""Run History parity for saved Heir runs: map hit sounds (#238), class tooltip and deck accents (#241)."""
import json, os, sys
from pathlib import Path
from oracle_protocol import call

profile = Path(sys.argv[1])
records = []

def send(command, **args):
    record = call(profile, dict(command=command, **args), timeout=90, expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])
    records.append(record)
    (profile / 'run-history-receipts.json').write_text(json.dumps(records, indent=2), encoding='utf-8')
    assert record['response']['ok'], record
    return record['response']['result']

r = send('run-history-parity')
print(json.dumps(r, indent=2), flush=True)
assert all(r['patched'].values()), r['patched']
expected = {'knight': (['slash_attack.mp3'], ['slash_attack.mp3']),
            'mage': (['blunt_attack.mp3'], ['heavy_attack.mp3']),
            'ranger': (['dagger_throw.mp3'], ['heavy_attack.mp3'])}
for cls, (small, big) in expected.items():
    assert r['inferred'][cls] == cls, r['inferred']
    assert r['sounds'][cls] == {'small': small, 'big': big}, (cls, r['sounds'][cls])
    tip = r['tips'][cls]
    assert tip['named'] in (tip['title'] or '') + tip['description'] and r['generic'] not in (tip['title'] or '') + tip['description'], tip
# Unknown class: the generic Heir falls back to the Knight slash; native characters keep their own sounds.
assert r['unknown'] == {'small': ['slash_attack.mp3'], 'big': ['slash_attack.mp3']}, r['unknown']
assert r['ironclad'] == {'small': ['blunt_attack.mp3'], 'big': ['heavy_attack.mp3']}, r['ironclad']
assert len(set(r['tints'].values())) == 4, r['tints']
print('Run History: class hit sounds, class tooltip names and class deck accents for saved Heir runs.')
