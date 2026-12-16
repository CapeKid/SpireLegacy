"""#212 tween motion and #217 size-scaled layout for the heir.

Motion: lunge on attack, knockback on hit, squash/glow on cast, each returning to the exact
resting transform (trait size and facing intact). Real card play and damage must also trigger it.
Layout: the native hitbox, health bar and VFX anchor must track the drawn sprite for the
smallest and largest size traits as they do at neutral size.
"""
import json, os, shutil, sys, time
from pathlib import Path
from oracle_protocol import call
root = Path(__file__).resolve().parents[1]
profile = Path(sys.argv[1]); tag = sys.argv[2] if len(sys.argv) > 2 else 'motion'
evidence = root / 'private/sts2-evidence'; evidence.mkdir(exist_ok=True)
records = []
def send(command, **args):
    record = call(profile, dict(command=command, **args), timeout=90, expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])
    records.append(record)
    (evidence / f'heir-motion-{tag}.json').write_text(json.dumps(records, indent=2), encoding='utf-8')
    response = record['response']; assert response['ok'], response
    return response['result']
def ready():
    for _ in range(150):
        state = send('state')
        if state['phase'] == 'Play': return state
        time.sleep(.15)
    raise TimeoutError('First fight did not become playable')
def shot(name):
    path = Path(send('screenshot')['path']); shutil.copy(path, evidence / f'heir-motion-{tag}-{name}.png')

def check_paid_pose(card, pose):
    before, = send('visual')
    assert before['pose'] == 'idle' and before['hasPowerStrip'], before
    play = send('presentation-paid', card=card, upgrade=False)
    assert play['accepted'] and play['energySpent'] == play['cost'], play
    for _ in range(30):
        after, = send('visual')
        if after['pose'] == 'idle':
            break
        time.sleep(.1)
    transitions = after['events'][len(before['events']):]
    assert transitions == [pose, 'idle'], (card, transitions, after)

layouts = {}
for cls, traits in [('knight', []), ('knight', ['small', 'mushroomgrow']), ('knight', ['large']), ('mage', []), ('ranger', ['large'])]:
    label = cls + '-' + ('+'.join(traits) or 'neutral')
    send('trait-speed', value=8)
    send('start', **{'class': cls, 'traits': traits, 'quick': True, 'manorTier': 0, 'seed': 'HEIR-MOTION-212'})
    ready(); send('trait-speed', value=1); time.sleep(.5)
    for pose, field in [('attack', 'forward'), ('hurt', 'back'), ('skill', 'glow'), ('power', 'rise')]:
        m = send('motion-probe', pose=pose)
        assert m['endScale'] == m['restScale'] and m['endPosition'] == m['restPosition'], m
        assert m['endSelfModulate'].startswith('(1, 1, 1, 1'), m
        assert not m['renderedWithRig'] and m['sampledFrames'] >= 3, m
        if pose == 'attack': assert m['forward'] >= 25 and m['back'] <= -4, m
        if pose == 'hurt': assert m['back'] <= -15 and m['forward'] <= 5, m  # Back ease settles with a small overshoot
        if pose == 'skill': assert m['glow'] >= 1.3 and m['minY'] <= .94 and m['maxY'] >= 1.04 and m['rise'] <= 1, m
        # Power-up (#240): rises with a stronger glow than an ordinary cast.
        if pose == 'power': assert m['glow'] >= 1.55 and m['rise'] >= 12 and m['minY'] <= .92 and m['maxY'] >= 1.08, m
        print(label, pose, {k: round(m[k], 3) for k in ('forward', 'back', 'rise', 'minY', 'maxY', 'glow')}, flush=True)
    send('trait-guard', amount=100)
    send('expansion-play', card=cls + '_strike', upgrade=False)
    send('trait-hit', amount=1)
    motions = send('visual')[0]['motions']
    assert 'attack' in motions and 'hurt' in motions, motions
    time.sleep(.6)
    if label in ('knight-neutral', 'mage-neutral', 'ranger-large'):
        check_paid_pose(cls + '_guard', 'skill')
        check_paid_pose({'knight': 'valor', 'mage': 'reservoir', 'ranger': 'quiver'}[cls], 'power')
        check_paid_pose('native_demon_form', 'power')
    layouts[label] = send('heir-layout')[0]; shot(label)
    print(label, 'layout', json.dumps(layouts[label]), flush=True)
    send('abandon')
(evidence / f'heir-layout-{tag}.json').write_text(json.dumps(layouts, indent=2), encoding='utf-8')
base = layouts['knight-neutral']; foot = base['hitbox']['y'] + base['hitbox']['h']
for label, v in layouts.items():
    if not label.startswith('knight-') or v is base: continue
    ratio = v['sprite']['h'] / base['sprite']['h']; hit = v['hitbox']
    assert abs(hit['h'] / base['hitbox']['h'] - ratio) < .02 and abs(hit['w'] / base['hitbox']['w'] - ratio) < .02, (label, ratio, hit)
    assert abs(hit['y'] + hit['h'] - foot) <= 2, (label, 'hitbox feet moved', hit)
    for anchor in ('vfx', 'intent'):
        expected = foot + (base[anchor]['y'] - foot) * ratio
        assert abs(v[anchor]['y'] - expected) <= 3, (label, anchor, v[anchor], expected)
    assert v['stateDisplay'] == base['stateDisplay'], (label, 'health bar should stay at the feet', v['stateDisplay'])
    print(label, f'hitbox/VFX/intent scale {ratio:.2f} about the feet', flush=True)
print('Heir motion and size-scaled layout check passed', flush=True)
