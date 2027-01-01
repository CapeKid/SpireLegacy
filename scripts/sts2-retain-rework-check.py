"""Exercise the cards that lost Retain or card draw, with paid plays in an isolated lab."""
import json, os, sys, time
from pathlib import Path
from oracle_protocol import call

profile = Path(sys.argv[1])
records = []

def send(command, **args):
    record = call(profile, dict(command=command, **args), timeout=120,
                  expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])
    records.append(record)
    (profile/'retain-rework-receipts.json').write_text(json.dumps(records, indent=2))
    assert record['response']['ok'], record
    assert {m['id'] for m in record['response']['metadata']['mods']}-{'BaseLibCompatibilityHelper'} in ({'BaseLib', 'SpireLegacy'}, {'BaseLib', 'SpireLegacyBeta'})
    return record['response']['result']

cases = {
    'knight': {
        'knight_sword_dance': ['plain', 'one', 'two'],
        'knight_patient_riposte': ['open', 'hurt', 'self', 'next-turn'],
        'knight_unbroken_wall': ['full'],
        'mage_memory_prism': ['skill', 'attack', 'power', 'dexterity', 'recovery', 'arrow'],
        'mage_eternal_bookmark': ['discard', 'draw-pile', 'exhaust', 'hand-cap', 'stacked'],
        'hearth_memory': ['empty', 'three'],
        'heirloom_blade': ['full'],
        'knight_bloodied_blade': ['nine'],
        'study': ['first', 'replay', 'generated', 'finish', 'maxed'],
        'knight_reforge': ['pair', 'single', 'empty'],
        'knight_battle_meditation': ['full'],
        'knight_bulwark': ['plain', 'stacked', 'enemy'],
    },
    'mage': {
        'fireball': ['empty', 'overload', 'one', 'double', 'draw', 'discard', 'free'],
        'mage_ember_dart': ['one', 'two', 'strength'],
        'reservoir': ['one', 'two', 'three'],
        'mage_celestial_spear': ['none', 'five', 'overload', 'next-turn'],
        'mage_rewrite': ['attack', 'status', 'empty'],
        'mage_warding_verse': ['none', 'one', 'two', 'replay'],
        'mage_geode_ward': ['plain', 'overloaded'],
        'mage_sun_in_a_bottle': ['none', 'two', 'self', 'next-turn'],
        'mage_hourglass': ['full'],
        'mage_book_of_embers': ['overload', 'plain', 'toxic'],
        'mage_tower_library': ['full', 'free'],
    },
    'ranger': {
        'snipe': ['empty', 'four', 'payoffs', 'replay', 'kill'],
        'ranger_ambush': ['only', 'skill', 'earlier', 'later', 'pair', 'dexterity', 'replay', 'turn'],
        'ranger_watch_the_wind': ['play', 'discard', 'repeat', 'dexterity', 'end-turn'],
        'ranger_forest_oracle': ['plain', 'stacked', 'dexterity', 'end-turn'],
        'volley': ['plain', 'idle', 'dexterity', 'replay', 'kill'],
        'ranger_poison_tip': ['again', 'volley', 'area', 'knife', 'replay', 'stack', 'blocked', 'empty'],
        'ranger_venom_reserve': ['play', 'discard', 'repeat', 'next-turn', 'end-turn'],
        'ranger_black_arrow': ['none', 'one', 'four', 'next-turn'],
        'ranger_long_vigil': ['none', 'rhythm', 'next-turn'],
        'ranger_serpent_oil': ['full'],
        'ranger_perch_discipline': ['none', 'two', 'three'],
        'ranger_hidden_knife': ['play', 'discard', 'repeat', 'strength', 'end-turn'],
        'ranger_reposition': ['full'],
        'knight_clean_armor': ['full'],
        # Last: Black Arrow counts cards these discard in the same turn.
        'ranger_spring_nock': ['play', 'once', 'twice', 'costly', 'discounted', 'expire', 'end-turn'],
        'ranger_light_pack': ['plain', 'stacked'],
        'ranger_scattershot': ['play', 'discard', 'repeat', 'strength', 'tipped', 'end-turn'],
    },
}
send('trait-speed', value=8)
for cls, cards in cases.items():
    for up in [False, True]:
        send('start', **{'class': cls, 'traits': [], 'quick': True, 'manorTier': 0, 'seed': 'RETAIN-REWORK'})
        for _ in range(150):
            if send('state')['phase'] == 'Play':
                break
            time.sleep(.1)
        else:
            raise TimeoutError('Run did not reach Play')
        for key, modes in cards.items():
            if key == 'mage_book_of_embers':  # Its Weak hits ALL enemies, so use the two-Nibbit fight.
                send('vigor-room')
                for _ in range(150):
                    if (state := send('state'))['phase'] == 'Play':
                        break
                    time.sleep(.1)
                assert len(state['enemies']) > 1, state
            for mode in modes:
                result = send('class-theme', card=key, upgrade=up, mode=mode)
                print(cls, up, key, mode, result, 'passed', flush=True)
        send('abandon')
