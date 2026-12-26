"""In game: Library bonus turns, Healing Garden bonus fights, their relic counter, reloads, older climbs and the one-time notice."""
import json, os, sys, time
from pathlib import Path
from oracle_protocol import call

profile = Path(sys.argv[1])
records = []

def send(command, **args):
    record = call(profile, dict(command=command, **args), timeout=120, expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])
    records.append(record)
    (profile/'manor-fights-receipts.json').write_text(json.dumps(records, indent=2))
    assert record['response']['ok'], record
    return record['response']['result']

def ready():
    for _ in range(300):
        if send('state')['phase'] == 'Play':
            return
        time.sleep(.1)
    raise TimeoutError('Fight did not reach Play')

def left(every, done):
    """What the counter shows after `done` turns or won fights; 0 means no such upgrade."""
    return every - done % every if every else 0

def look(turn, won, library, garden, **args):
    """One turn: cards drawn, relic counter, glow and tooltips."""
    seen = send('manor-fights', hp=40, **args)
    assert seen['turn'] == turn and seen['FightsWon'] == won, (turn, won, seen)
    assert seen['hand'] == 5 + (library > 0 and turn % library == 0), (turn, library, seen)
    shown = left(library, turn) or left(garden, won)
    assert (seen['counter'], seen['ShowCounter'], seen['status']) == (shown, shown > 0, 'Active' if shown == 1 else 'Normal'), (turn, won, seen)
    tips = '\n'.join(seen['tips'])
    assert (f'Every {library} turns, draw 1 extra card.' in tips) == (library > 0) and (f'Turns until the extra card: {left(library, turn)}.' in tips) == (library > 0), seen
    assert (f'Every {garden} fights, heal 2 HP' in tips) == (garden > 0) and '{' not in tips, seen
    return seen

def next_turn(turn):
    send('turn')
    for _ in range(300):
        if send('manor-fights', hp=40)['turn'] == turn and send('state')['phase'] == 'Play':
            return
        time.sleep(.1)
    raise TimeoutError(f'Turn {turn} did not start')

def win(won, library, garden):
    """Win the fight: only the Garden's fights heal, and the counter then follows the Garden."""
    send('manor-fights', hp=20); send('kill')
    after = send('manor-fights')
    assert after['hp'] == 20 + (2 if left(garden, won) == 1 else 0) and after['FightsWon'] == won + 1, (won, after)
    shown = left(garden, won + 1)
    assert (after['counter'], after['ShowCounter'], after['status']) == (shown, shown > 0, 'Active' if shown == 1 else 'Normal'), (won, after)
    assert not any('Turns until' in tip for tip in after['tips']), after
    return after

for tier, interval in [(0, 0), (1, 4), (2, 2)]:
    send('start', **{'class': 'ranger', 'traits': [], 'quick': True, 'manorTier': tier, 'seed': 'MANOR-FIGHTS'})
    ready()
    for won in range(5):
        look(1, won, interval, interval)
        # The Library counts turns from 1 again in the second fight.
        if won < 2:
            for turn in range(2, 6 if won == 0 else 3):
                next_turn(turn); look(turn, won, interval, interval)
        after = win(won, interval, interval)
        if tier == 2 and won == 0:
            # Leaving and reloading keeps the count and the glow.
            send('save'); send('resume')
            again = send('manor-fights')
            assert (again['FightsWon'], again['counter'], again['status']) == (1, 1, 'Active'), (after, again)
        send('enter', room='Monster'); ready()
    print('Manor tier', tier, 'passed', flush=True)
    send('abandon'); send('select')

# A climb begun before the change keeps 1 extra card every turn and 2 HP after every fight, without a counter.
send('start', **{'class': 'knight', 'traits': [], 'quick': True, 'manorTier': 2, 'seed': 'MANOR-FIGHTS'}); ready()
send('manor-fights', oldRules=True); send('kill')
for number in (2, 3):
    send('enter', room='Monster'); ready()
    for turn in (1, 2):
        if turn == 2: next_turn(2)
        before = send('manor-fights', hp=20)
        assert before['hand'] == 6 and not before['ShowCounter'], before
    send('kill')
    assert send('manor-fights')['hp'] == 22
send('abandon'); send('select')

# The conversion notice stays until the Manor page showing it is closed.
def told():
    send('manor')
    shown = any((c['text'] or '').startswith('The Library and Healing Garden changed.') for c in send('manor-audit')['controls'])
    send('close')
    return shown
assert not told()
send('manor-notice')
assert told() and not told() and not send('lifecycle-state')['persisted']['manorNotice']
print('Library turns, Healing Garden fights, counter, reload, older climbs and notice passed.', flush=True)
