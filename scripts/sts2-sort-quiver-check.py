"""Sort Quiver refunds Energy for discarding an Attack once per turn; upgrade draws 3 and discards 2 (2.0.7)."""
import json, os, sys, time
from pathlib import Path
from oracle_protocol import call

profile = Path(sys.argv[1])
records = []

def send(command, **args):
    record = call(profile, dict(command=command, **args), timeout=120,
                  expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])
    records.append(record)
    (profile/'sort-quiver-receipts.json').write_text(json.dumps(records, indent=2))
    assert record['response']['ok'], record
    return record['response']['result']

for upgraded in [False, True]:
    send('start', **{'class': 'ranger', 'traits': [], 'quick': True, 'manorTier': 0, 'seed': 'SORT-QUIVER'})
    for _ in range(150):
        if send('state')['phase'] == 'Play': break
        time.sleep(.1)
    else: raise TimeoutError('combat')
    r = send('balance-audit-sort-quiver', upgrade=upgraded)
    draw, discard = (3, 2) if upgraded else (2, 1)
    first, second = r['plays']
    # Each discarded Attack counts for Hunter Rhythm: upgraded, the second play discards the third and draws 1 more.
    for play, rhythm in ((first, 0), (second, int(upgraded))):
        assert play['drawn'] == draw + rhythm and play['discarded'] == discard and play['pile'] == 'Discard', r
    assert first['energySpent'] == 0, ('first Attack discard should refund', r)
    assert second['energySpent'] == 1, ('second play in the same turn must not refund', r)
    assert r['rewardTurn'] == r['turn'], r
    print('sort quiver', 'upgraded' if upgraded else 'base', r, 'passed', flush=True)
    send('abandon')
print('Sort Quiver draws 2/3, discards 1/2, and refunds its Energy once per turn.')
