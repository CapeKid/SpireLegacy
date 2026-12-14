"""Capture one Heir class beside Ironclad in two fresh ENet labs."""
import argparse
import json
import shutil
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

from oracle_protocol import call

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('host', type=Path)
parser.add_argument('guest', type=Path)
parser.add_argument('port', type=int)
parser.add_argument('heir_class', choices=('knight', 'mage', 'ranger'))
args = parser.parse_args()
host, guest, port, cls = args.host, args.guest, args.port, args.heir_class
receipts = []


def send(profile, command, **args):
    record = call(profile, dict(command=command, **args), timeout=90)
    assert record['response']['ok'], record
    return record


def result(profile, command, **args):
    record = send(profile, command, **args)
    receipts.append(record)
    return record['response']['result']


def together(executor, command, **args):
    first = executor.submit(send, host, command, **args)
    second = executor.submit(send, guest, command, **args)
    receipts.extend([first.result(), second.result()])


def until(predicate, description):
    deadline = time.monotonic() + 45
    while time.monotonic() < deadline:
        if predicate():
            return
        time.sleep(.25)
    raise TimeoutError(description)


def lobby_ready():
    states = [result(profile, 'coop-state') for profile in (host, guest)]
    return states[0]['session'] and states[0]['session'] == states[1]['session'] and all(len(s['lobby']) == 2 for s in states)


def opened_starting_room():
    return all(result(profile, 'coop-state')['room'] for profile in (host, guest))


def in_combat():
    states = [result(profile, 'coop-state') for profile in (host, guest)]
    return all(state['players'] and all(player['phase'] == 'Play' for player in state['players']) for state in states)


try:
    with ThreadPoolExecutor(max_workers=2) as executor:
        result(host, 'coop-host', **{'class': 'ironclad', 'port': port, 'seed': 'HEIR-HANDS'})
        result(guest, 'coop-join', **{'class': cls, 'port': port})
        until(lobby_ready, 'The mixed-character lobby did not synchronize')
        result(host, 'coop-ready')
        result(guest, 'coop-ready')
        until(opened_starting_room, 'Both players did not reach the starting room')
        result(host, 'coop-vote')
        result(guest, 'coop-vote')
        until(in_combat, 'Both players did not reach their first combat')
        together(executor, 'enter', room='Treasure')
        together(executor, 'hand-open-chest')
        for width, height in ((1280, 800), (1920, 1080)):
            result(host, 'manor-resize', width=width, height=height)
            for gesture in ('point', 'rock', 'paper', 'scissors'):
                hands = result(host, 'hand-gesture', gesture=gesture)
                native = next(hand for hand in hands if not hand['heirClass'])
                heir = next(hand for hand in hands if hand['heirClass'] == cls)
                assert 'ironclad_' + gesture in native['ResourcePath'], hands
                assert heir['ResourcePath'].endswith(f'/hands/{cls}-{gesture}.png'), hands
                assert (heir['width'], heir['height']) == (424, 1200), hands
                # Imported native textures can report a narrower logical width than their block-padded image.
                assert abs(heir['width'] - native['width']) <= 3 and heir['height'] == native['height'], hands
                time.sleep(.5)
                shot = result(host, 'screenshot')
                assert shot['error'] == 'Ok', shot
                shutil.copy2(shot['path'], host / f'{cls}-{gesture}-{width}x{height}.png')
        print(cls, 'all four remote hands present at both resolutions', flush=True)
finally:
    (host / 'hand-gesture-receipts.json').write_text(json.dumps(receipts, indent=2), encoding='utf-8')
