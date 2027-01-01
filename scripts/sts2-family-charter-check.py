"""Verify Family Charter's native shop slot, opening effect, and saved ownership."""
import sys
import time
from pathlib import Path

from oracle_protocol import call

profile = Path(sys.argv[1])


def send(peer, command, **kwargs):
    reply = call(peer, dict(command=command, **kwargs), timeout=90)['response']
    assert reply['ok'], reply
    return reply['result']


def ready(peer, turn=1):
    for _ in range(120):
        players = send(peer, 'charter-state')
        if all(player['phase'] == 'Play' and player['turn'] == turn for player in players):
            return players
        time.sleep(.2)
    raise TimeoutError(f'Players did not reach turn {turn}')


def primed(player, cls):
    return player['rhythm'] if cls == 'ranger' else player['charges']


if len(sys.argv) > 2:
    guest, port = Path(sys.argv[2]), int(sys.argv[3])
    send(profile, 'coop-host', **{'class': 'mage', 'port': port, 'seed': 'FAMILY-CHARTER'})
    send(guest, 'coop-join', **{'class': 'ranger', 'port': port})
    peers = (profile, guest)
    for _ in range(120):
        host_state, guest_state = (send(peer, 'coop-state') for peer in peers)
        if host_state['session'] and host_state['session'] == guest_state['session'] and all(len(state['lobby'] or []) == 2 for state in (host_state, guest_state)):
            break
        time.sleep(.2)
    else:
        raise TimeoutError('Family selection did not synchronize')
    for peer in peers:
        send(peer, 'coop-ready')
    for _ in range(120):
        if all(send(peer, 'coop-state')['room'] for peer in peers):
            break
        time.sleep(.2)
    else:
        raise TimeoutError('Co-op starting room did not open')
    assert send(profile, 'charter-buy', owner=1)[0]['charter'] == [False]
    for _ in range(120):
        if send(guest, 'charter-state')[0]['charter'] == [False]:
            break
        time.sleep(.2)
    else:
        raise TimeoutError('The merchant purchase did not synchronize')
    for peer in peers:
        send(peer, 'coop-vote')
    observed = [ready(peer) for peer in peers]
    assert observed[0] == observed[1], observed
    owner, ally = observed[0]
    assert owner['charges'] == 1 and owner['charter'] == [True], owner
    assert ally['rhythm'] == 0 and ally['charter'] == [], ally
    print('Mixed Heir co-op agrees on the owner-only opener', flush=True)
else:
    for cls in ('knight', 'mage', 'ranger'):
        send(profile, 'start', **{'class': cls, 'quick': True, 'traits': [], 'manorTier': 0, 'seed': 'FAMILY-CHARTER'})
        player, = ready(profile)
        assert primed(player, cls) == 0, player
        if cls == 'knight':
            inventory = send(profile, 'relic-info')
            assert any('FAMILY_CHARTER' in key for key in inventory['shops']), inventory
            assert all('FAMILY_CHARTER' not in key for key in inventory['drops']), inventory
            assert not any('FAMILY_CHARTER' in relic['id'] for pool in inventory['native'] for relic in pool['relics'])
        bought, = send(profile, 'charter-buy', owner=player['owner'])
        assert bought['charter'] == [False] and primed(bought, cls) == 0, bought
        send(profile, 'enter', room='Monster')
        first, = ready(profile)
        assert first['charter'] == [True] and primed(first, cls) == 1, first
        send(profile, 'save')
        send(profile, 'resume')
        assert len(send(profile, 'charter-state')[0]['charter']) == 1
        send(profile, 'enter', room='Monster')
        resumed, = ready(profile)
        assert resumed['charter'] == [True] and primed(resumed, cls) == 1, resumed
        if cls == 'knight':
            assert send(profile, 'presentation-paid', card='knight_strike', upgrade=False)['accepted']
        send(profile, 'turn')
        second, = ready(profile, turn=2)
        # Knight keeps Charter's Discipline through Attacks: 2 after a natural gain, 0 if an enemy hit reset it.
        # A repeated opener would show 1 or 3.
        # Mage keeps the unspent charge between turns; a repeated opener would show 2.
        assert second['charter'] == [True] and primed(second, cls) in {'knight': (0, 2), 'mage': (1,), 'ranger': (0,)}[cls], second
        print(cls, 'shop purchase, opening effect, resume, and no repeat on turn two passed', flush=True)
