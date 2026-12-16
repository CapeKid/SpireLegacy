"""Check authored Heir poses and the legacy fallback in combat, rest, and shops."""
import json
import shutil
import sys
import time
from pathlib import Path
from oracle_protocol import call

profile = Path(sys.argv[1])
repo = Path(__file__).resolve().parents[1]
animations = json.loads((repo / 'sheets/character_anim.json').read_text(encoding='utf-8'))


def send(command, **args):
    reply = call(profile, dict(command=command, **args), timeout=90)['response']
    assert reply['ok'], reply
    return reply['result']


def ready():
    for _ in range(150):
        state = send('state')
        if state['phase'] == 'Play':
            return state
        time.sleep(.15)
    raise TimeoutError('First fight did not reach play')


def screenshot(label):
    result = send('screenshot')
    assert result['error'] == 'Ok', result
    shutil.copy2(result['path'], profile / f'{label}.png')


for cls in ('knight', 'mage', 'ranger'):
    send('start', **{'class': cls, 'quick': True, 'traits': [], 'manorTier': 0, 'seed': 'CLASS-SIZE-COMPARISON'})
    ready()
    declared = {row['state']: row['frames'] for row in animations if row['classId'] == cls}
    for source, target in [('cast', 'skill'), ('die', 'dead')]:
        declared[target] = declared.pop(source)
    combat, = send('visual')
    assert 'power' in declared and combat['hasPowerStrip'] and combat['rigBones'] == 13 and combat['showsRig'], (cls, declared, combat)
    assert all(combat['poseFrames'][pose] == count for pose, count in declared.items()), combat
    assert send('heir-frame-fallback', **{'class': cls}) == {'idle': 4, 'cast': 1, 'hurt': 1}
    fallback = send('heir-rig-fallback', **{'class': cls})
    assert fallback == {'bones': 0, 'frames': declared['idle'], 'hasPowerStrip': True}, fallback
    screenshot(f'{cls}-first-fight')
    for pose in ('attack', 'skill', 'hurt', 'victory'):
        motion = send('motion-probe', pose=pose, capture=pose == 'attack')
        if pose == 'victory':
            assert not motion['renderedWithRig'] and motion['sampledFrames'] >= 3, motion
        else:
            assert not motion['renderedWithRig'] and motion['sampledFrames'] >= 3, motion
            if pose == 'attack':
                assert motion['screenshot'] and Path(motion['screenshot']).is_file(), motion
        assert pose in send('visual')[0]['events']
    for room in ('RestSite', 'Shop'):
        send('enter', room=room)
        observed = set()
        for _ in range(18):
            details, = send('room-visual')
            assert details['classId'] == cls and details['frames'] == declared['idle'] and details['rigBones'] == 13, details
            observed.add(details['frame'])
        assert len(observed) >= 3, observed
        screenshot(f'{cls}-{room}')
        if room == 'RestSite':
            assert 'skill' in send('presentation-rest')['events']
        else:
            assert send('presentation-shop')['bought']
            assert 'skill' in send('room-visual')[0]['events']
    send('enter', room='Monster')
    ready()
    send('kill', player=True)
    time.sleep(1.1)
    final, = send('ending-visual')
    sprite, = final['sprites']
    assert sprite['classId'] == cls and sprite['pose'] == 'dead' and sprite['frames'] == declared['dead'], sprite
    assert sprite['frame'] == declared['dead'] - 1 and len(sprite['deathFrames']) == declared['dead'], sprite
    assert not sprite['showsRig'] and not sprite['placeholderVisible'], sprite
    screenshot(f'{cls}-death')
    print(cls, 'combat, rest, shop, death, and fallback frame counts passed', flush=True)
