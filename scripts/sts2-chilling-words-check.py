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

cards = {'mage_chilling_words': (1, (1, 2), (0, 0), (2, 4), (0, 0), False)}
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
for upgraded in (False, True):
    for decline in (False, True):
        choice = send('card-choice-boundary', card='mage_chilling_words', upgrade=upgraded, decline=decline)
        assert (choice['cost'], choice['Min'], choice['Max'], choice['options']) == (1, 0, 2, 2), choice
        assert choice['deckPreserved'] and choice['saveDuringChoice'], choice
        evidence.append(choice)
        print(f'Scry 2 verified, upgraded={upgraded}, decline={decline}', flush=True)

send('abandon')
(profile / 'chilling-words-evidence.json').write_text(json.dumps(evidence, indent=2), encoding='utf-8')
