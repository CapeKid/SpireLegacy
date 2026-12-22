"""Exercise the Knight Discipline and Ranger Hunter Rhythm payoffs with paid plays in an isolated lab."""
import json, os, sys, time
from pathlib import Path
from oracle_protocol import call

profile = Path(sys.argv[1])
records = []

def send(command, **args):
    record = call(profile, dict(command=command, **args), timeout=120,
                  expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])
    records.append(record)
    (profile/'discipline-receipts.json').write_text(json.dumps(records, indent=2))
    assert record['response']['ok'], record
    assert {m['id'] for m in record['response']['metadata']['mods']}-{'BaseLibCompatibilityHelper'} in ({'BaseLib', 'SpireLegacy'}, {'BaseLib', 'SpireLegacyBeta'})
    return record['response']['result']

cases = {
    'knight': {
        'knight_guardian_angel': ['streak', 'thorns'],
        'fortify': ['none', 'some'],
        'knight_shield_drill': ['full'],
        'knight_tower_guard': ['open', 'guarded'],
        'knight_pommel_knock': ['full'],
        'knight_royal_execution': ['full', 'low', 'auto', 'replay'],
        'challenge': ['full'],
        'knight_grit_teeth': ['full'],
        'shieldwall': ['none', 'some'],
        'valor': ['full'],
        'knight_last_stand': ['full'],
        'knight_measured_cut': ['none', 'some'],
        'knight_tactical_pause': ['full'],
    },
    'ranger': {
        'challenge': ['full'],
        'knight_last_stand': ['full'],
        'volley': ['plain', 'rhythm'],
        'ranger_barbed_arrow': ['plain', 'rhythm'],
        'ranger_hooked_arrow': ['plain', 'rhythm'],
        'ranger_patient_hunter': ['full'],
        'ranger_trail_sense': ['plain', 'ready'],
        'ranger_deadeye': ['plain', 'rhythm'],
        'ranger_running_shot': ['plain', 'rhythm'],
        'ranger_crippling_bolt': ['plain', 'vulnerable'],
    },
    'mage': {
        'challenge': ['full'],
        'knight_last_stand': ['full'],
        'mage_mana_shield': ['empty', 'charged'],
        'mage_conduit_lance': ['plain', 'flow'],
        'mage_mystic_echo': ['plain', 'used'],
        'mage_arcane_refill': ['full'],
        'mage_rune_familiar': ['full'],
        'mage_spell_threads': ['full'],
    },
}
send('trait-speed', value=8)
for cls, cards in cases.items():
    for up in [False, True]:
        send('start', **{'class': cls, 'traits': [], 'quick': True, 'manorTier': 0, 'seed': 'DISCIPLINE'})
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
