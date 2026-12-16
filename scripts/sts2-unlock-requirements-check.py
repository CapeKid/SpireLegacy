"""Native unlock requirements ignore the Heir (#245): run the real post-run epoch checks on throwaway progress."""
import json, os, sys
from pathlib import Path
from oracle_protocol import call

profile = Path(sys.argv[1])
record = call(profile, dict(command='unlock-requirements'), timeout=90, expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])
(profile / 'unlock-requirements-receipt.json').write_text(json.dumps(record, indent=2), encoding='utf-8')
assert record['response']['ok'], record
r = record['response']['result']
print(json.dumps(r, indent=2), flush=True)
assert r['patchOwned'] and r['callsNativeCharacters'] and not r['callsAllCharacters'], r
assert r['heirInAllCharacters'] and r['heirSelectable'], 'The Heir must stay registered and playable.'
assert not any('HEIR' in c.upper() for c in r['natives']), r['natives']
gated = set(r['allNatives']) - set(r['oneMissing'])
# With every native character at Ascension 10 and no Heir runs, the all-character unlocks open.
assert gated, ('No all-character unlock opened without Heir runs', r['allNatives'], r['oneMissing'])
# Native requirements still apply: one missing native character keeps them closed.
# Heir stats change nothing, and an Heir run gets the same all-character unlocks.
assert r['withHeir'] == r['allNatives'], (r['withHeir'], r['allNatives'])
assert gated <= set(r['heirRun']), (gated, r['heirRun'])
print('Unlock requirements: all-character unlocks need native characters only:', sorted(gated))
