import json
import os
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'scripts'))
from oracle_protocol import call

profile = Path(sys.argv[1])

def send(command, **args):
    response = call(profile, dict(command=command, **args), timeout=90,
                    expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])['response']
    assert response['ok'], response
    return response['result']

def wait_for_play():
    for _ in range(150):
        state = send('state')
        if state['phase'] == 'Play':
            return state
        time.sleep(.15)
    raise TimeoutError('Run did not reach Play')

def amount(enemy, power):
    return sum(p['amount'] for p in enemy['powers'] if p['id'].lower().endswith(power))

def charges():
    return next((power['display'] for power in send('state')['powers'] if power['id'].endswith('P_CLASS')), 0)

def spend_charges():
    # Charges carry over (2.0.22): a paid Strike spends one, or all three when it Overloads.
    for _ in range(4):
        if charges() == 0: return
        send('card-resolution', card='mage_strike', upgrade=False, mode='normal')
    raise AssertionError('Arcane Charges were not spent')

# Cost, Weak, Vulnerable, Block, total damage per target, hits all enemies.
cards = {
    'ranger_tripwire': (1, (1, 1), (0, 0), (5, 8), (0, 0), False),
    'mage_chilling_words': (1, (1, 2), (0, 0), (4, 6), (0, 0), False),
    'mage_frost_ring': (1, (1, 1), (0, 0), (0, 0), (3, 6), True),
    'knight_merciless': (1, (2, 2), (2, 2), (0, 0), (6, 9), False),
    'mage_hex_rain': (2, (2, 2), (1, 1), (0, 0), (5, 8), True),
    'knight_pommel_knock': (1, (0, 0), (0, 0), (0, 0), (5, 5), False),  # 2.0.18: 5 + 2 per Discipline (3 upgraded); fixture has none
    'frost': (1, (2, 3), (0, 0), (0, 0), (6, 8), False),
    'knight_meteor_hammer': (2, (1, 1), (0, 0), (0, 0), (15, 18), False),
    'mage_frozen_spear': (2, (2, 2), (1, 1), (0, 0), (10, 14), False),
}
send('trait-speed', value=8)
send('start', **{'class':'mage','traits':[],'quick':True,'manorTier':0,'seed':'SPIRELEGACY-CARDS-52'})
state = wait_for_play()
if sum(enemy['hp'] > 0 for enemy in state['enemies']) < 2:
    send('autoplay-start-fixture')
    state = wait_for_play()
assert sum(enemy['hp'] > 0 for enemy in state['enemies']) >= 2, state
evidence = []
for card, (cost, weak, vulnerable, block, damage, aoe) in cards.items():
    for tier in (0, 1):
        spend_charges()
        played = send('card-resolution', card=card, upgrade=bool(tier), mode='normal')
        assert (played['cost'], played['blockDelta']) == (cost, block[tier]), played
        enemies = [enemy for enemy in send('state')['enemies'] if enemy['hp'] > 0]
        assert len(enemies) >= 2
        for index, enemy in enumerate(enemies):
            hit = aoe or index == 0
            assert amount(enemy, 'weak_power') == (weak[tier] if hit else 0), (card, tier, enemies)
            assert amount(enemy, 'vulnerable_power') == (vulnerable[tier] if hit else 0), (card, tier, enemies)
            assert played['damage'][index] == (damage[tier] if hit else 0), played
        assert played['conserved'] and played['saveRoundTrip'], played
        evidence.append(dict(card=card, tier=tier, played=played, enemies=enemies))
        print(f'{card} upgrade={bool(tier)} verified', flush=True)
send('abandon')
(profile / 'weak-balance-evidence.json').write_text(json.dumps(evidence, indent=2), encoding='utf-8')
