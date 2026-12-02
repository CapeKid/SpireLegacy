"""Exercise the post-2.0.0 class-theme card redesigns with paid plays in an isolated lab."""
import json, os, sys, time
from pathlib import Path
from oracle_protocol import call

profile = Path(sys.argv[1])
records = []

def send(command, **args):
    record = call(profile, dict(command=command, **args), timeout=120,
                  expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])
    records.append(record)
    (profile/'class-theme-receipts.json').write_text(json.dumps(records, indent=2))
    assert record['response']['ok'], record
    assert {m['id'] for m in record['response']['metadata']['mods']}-{'BaseLibCompatibilityHelper'} in ({'BaseLib', 'SpireLegacy'}, {'BaseLib', 'SpireLegacyBeta'})
    return record['response']['result']

cases = {
    'knight': {
        'bastion': ['full'],
        'knight_executioner_axe': ['full', 'execute'],
        'knight_battlefield_recovery': ['full', 'none'],
        'knight_vengeful_armor': ['full'],
    },
    'mage': {
        'fireball': ['full'],
        'mage_inferno_wave': ['plain', 'flow'],
        'mage_blood_to_mana': ['full'],
        'surge': ['full'],
    },
    'ranger': {
        'snipe': ['plain', 'rhythm', 'free'],
        'retreat': ['full'],
    },
}
send('trait-speed', value=8)
for cls, cards in cases.items():
    for up in [False, True]:
        send('start', **{'class': cls, 'traits': [], 'quick': True, 'manorTier': 0, 'seed': 'CLASS-THEME'})
        for _ in range(150):
            if send('state')['phase'] == 'Play':
                break
            time.sleep(.1)
        else:
            raise TimeoutError('Run did not reach Play')
        for key, modes in cards.items():
            for mode in modes:
                result = send('class-theme', card=key, upgrade=up, mode=mode)
                print(cls, up, key, mode, result, 'passed', flush=True)
        send('abandon')
