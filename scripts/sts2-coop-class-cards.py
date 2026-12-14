"""Exercise class rewards and plays on a fresh solo lab or a two-peer ENet pair."""
import argparse
import json
import shutil
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

from oracle_protocol import call

root = Path(__file__).resolve().parents[1]
cards = json.loads((root / 'sheets/coop_cards.json').read_text(encoding='utf-8'))
token = 'ranger_loaned_arrow'
classes = ('knight', 'mage', 'ranger')
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('host', type=Path)
parser.add_argument('host_class', nargs='?', choices=(*classes, 'ironclad'))
parser.add_argument('--guest', type=Path)
parser.add_argument('--guest-class', choices=(*classes, 'ironclad'))
parser.add_argument('--port', type=int, default=47500)
args = parser.parse_args()
host, guest = args.host, args.guest
if guest and not (args.host_class and args.guest_class):
    parser.error('Provide both classes for a two-peer check.')
evidence = host / 'class-card-check.jsonl'


def send(profile, command, **arguments):
    record = call(profile, dict(command=command, **arguments), timeout=90)
    with evidence.open('a', encoding='utf-8') as log:
        print(json.dumps(dict(peer=profile.name, **record)), file=log)
    assert record['response']['ok'], record['response']
    return record['response']['result']


def until(predicate, label):
    limit = time.monotonic() + 45
    while time.monotonic() < limit:
        if predicate():
            return
        time.sleep(.25)
    raise TimeoutError(label)


def state():
    return [send(peer, 'coop-state') for peer in (host, guest)]


def lobby_ready():
    a, b = state()
    return a['session'] and a['session'] == b['session'] and all(len(s['lobby'] or []) == 2 for s in (a, b))


def in_combat():
    return all(s['players'] and all(p['phase'] == 'Play' for p in s['players']) for s in state())


def snapshot():
    first, second = [send(peer, 'coop-card-snapshot') for peer in (host, guest)]
    assert first == second, (first, second)
    return first


def power(unit, key, applier):
    return next((p['Amount'] for p in unit['powers'] if p['key'] == key and p['applier'] == applier), 0)


def play(peer, key, chooser=None, count=0):
    if chooser:
        with ThreadPoolExecutor() as executor:
            choosing = executor.submit(send, chooser, 'coop-card-choose', count=count)
            result = send(peer, 'coop-card-play', card=key)
            assert choosing.result() == {'owner': result['targetOwner'], 'selected': count}
    else:
        result = send(peer, 'coop-card-play', card=key)
    assert result['checksum']
    for profile in (host, guest):
        assert send(profile, 'power-coop-checkpoint', minimum=result['next'])['enabled']
    return result


def check_card(card_key, owner_index, upgraded):
    owner, ally = (host, guest) if owner_index == 0 else (guest, host)
    ally_index = 1 - owner_index
    owner_id, ally_id = owner_index + 1, ally_index + 1
    for peer in (host, guest):
        send(peer, 'coop-card-prepare', card=card_key, owner=owner_id, upgrade=upgraded)
    if card_key in ('knight_muster', 'ranger_crossfire'):
        play(ally, 'StrikeIronclad')
    prior = snapshot()
    actor_before, ally_before = prior['players'][owner_index], prior['players'][ally_index]
    if not upgraded and card_key in ('knight_squires_guard', 'mage_charge_gift', 'ranger_pass_the_quiver'):
        shot = send(owner, 'screenshot')
        assert shot['error'] == 'Ok', shot
        shutil.copy2(shot['path'], host / f'{card_key}.png')
    result = play(owner, card_key, chooser=ally if card_key == 'mage_margin_notes' else None, count=2+upgraded)
    after = snapshot()
    actor, target = after['players'][owner_index], after['players'][ally_index]
    assert target['energy'] == ally_before['energy'], (card_key, target)
    if card_key in ('knight_squires_guard', 'knight_sworn_protector', 'mage_shared_study', 'mage_charge_gift',
                    'mage_arcane_tether', 'mage_margin_notes', 'ranger_pass_the_quiver'):
        assert result['target'] == 'AnyAlly' and result['targetOwner'] == ally_id, result

    if card_key == 'knight_squires_guard':
        assert target['block'] - ally_before['block'] == 6 + 3 * upgraded
        assert actor['block'] == actor_before['block'] and power(target, 'squire_edge', owner_id) == 2 + upgraded
        play(ally, 'StrikeIronclad')
        assert power(snapshot()['players'][ally_index], 'squire_edge', owner_id) == 0
    elif card_key == 'knight_hold_the_gate':
        assert actor['block'] - actor_before['block'] == 8 + 4 * upgraded
        assert power(target, 'CoveredPower', owner_id) == 1
    elif card_key == 'knight_muster':
        assert actor['charges'] == 1 and prior['enemies'][0]['hp'] > after['enemies'][0]['hp']
    elif card_key == 'knight_sworn_protector':
        assert power(target, 'sworn_protector', owner_id) == 3 + upgraded
        play(owner, 'DefendIronclad')
        assert snapshot()['players'][ally_index]['block'] - target['block'] == 3 + upgraded
    elif card_key == 'knight_household_guard':
        assert power(actor, 'household_guard', owner_id) == 1
        play(ally, 'DefendIronclad')
        play(owner, 'StrikeIronclad')
        assert after['enemies'][0]['hp'] - snapshot()['enemies'][0]['hp'] == 7
    elif card_key in ('mage_shared_study', 'mage_charge_gift'):
        sent = (1 if card_key == 'mage_shared_study' else 2) + upgraded
        assert len(target['hand']) - len(ally_before['hand']) == sent
        assert actor['charges'] == 1 and len(actor['hand']) == len(actor_before['hand']) - 1
    elif card_key == 'mage_ward_circle':
        assert actor['charges'] == 2
        assert actor['block'] - actor_before['block'] == target['block'] - ally_before['block'] == 7 + 3 * upgraded
    elif card_key == 'mage_arcane_tether':
        assert power(target, 'arcane_tether', owner_id) == 1
        play(ally, 'DefendIronclad')
        assert snapshot()['players'][owner_index]['charges'] == actor['charges'] + 1
    elif card_key == 'mage_margin_notes':
        assert sum(c['upgraded'] for c in target['hand']) == 2 + upgraded
        assert sum(c['upgraded'] for c in actor['hand']) == 0
        assert any(c['key'] == card_key for c in actor['exhaust'])
    elif card_key == 'ranger_quarry_call':
        assert power(after['enemies'][0], 'quarry_mark', owner_id) == 2 + upgraded
        play(ally, 'StrikeIronclad')
        assert power(snapshot()['enemies'][0], 'PoisonPower', owner_id) == 2 + upgraded
    elif card_key == 'ranger_pass_the_quiver':
        assert [c['owner'] for c in target['hand'] if c['key'] == token] == [ally_id] * (2 + upgraded)
        assert not any(c['key'] == token for c in actor['hand'])
        play(ally, token)
        assert any(c['key'] == token and c['owner'] == ally_id for c in snapshot()['players'][ally_index]['exhaust'])
    elif card_key == 'ranger_screening_volley':
        assert target['block'] - ally_before['block'] == 4 + 2 * upgraded and actor['block'] == actor_before['block']
        assert all(a['hp'] < b['hp'] for a, b in zip(after['enemies'], prior['enemies']))
    elif card_key == 'ranger_lead_the_hunt':
        assert power(actor, 'lead_the_hunt', owner_id) == 1
        for _ in range(3):
            play(ally, 'StrikeIronclad')
        checked = snapshot()
        assert power(checked['enemies'][0], 'VulnerablePower', owner_id) >= 1
        assert len(checked['players'][ally_index]['hand']) == len(target['hand']) - 2
    elif card_key == 'ranger_crossfire':
        assert power(after['enemies'][0], 'VulnerablePower', owner_id) >= 1
        assert len(actor['hand']) >= len(actor_before['hand'])
    print(card_key, 'upgraded' if upgraded else 'base', 'both peers agree', flush=True)


expected_art = {row['cardId'] for row in cards} | {token}
art = send(host, 'coop-card-portraits')
assert {row['key'] for row in art} == expected_art
assert all(row['path'] == f"heir/cards/{row['key']}.png" and (row['width'], row['height']) == (250, 190) for row in art), art
if not guest:
    for cls in classes:
        send(host, 'start', **{'class': cls, 'traits': [], 'quick': True, 'seed': 'COOP-CLASS-CARDS'})
        result = send(host, 'coop-card-rewards')
        assert result == {'multiplayer': False, 'found': []}, result
        print(cls, 'solo reward exclusion and all portraits passed', flush=True)
else:
    send(host, 'coop-host', **{'class': args.host_class, 'port': args.port, 'seed': 'COOP-CLASS-CARDS'})
    send(guest, 'coop-join', **{'class': args.guest_class, 'port': args.port})
    until(lobby_ready, 'Co-op lobby did not synchronize')
    send(host, 'coop-ready')
    send(guest, 'coop-ready')
    until(lambda: all(s['room'] for s in state()), 'Starting room did not open')
    send(host, 'coop-vote')
    send(guest, 'coop-vote')
    until(in_combat, 'Both peers did not enter combat')
    for index, cls in enumerate((args.host_class, args.guest_class)):
        if cls not in classes:
            continue
        expected = {row['cardId'] for row in cards if row['classId'] == cls}
        # Reproduce the same owner reward rolls on both peers before combat assertions.
        for peer in (host, guest):
            result = send(peer, 'coop-card-rewards', owner=index + 1)
            assert result == {'multiplayer': True, 'found': sorted(expected)}, result
        for upgraded in (False, True):
            for key in sorted(expected):
                check_card(key, index, upgraded)
