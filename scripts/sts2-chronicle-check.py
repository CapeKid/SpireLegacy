"""Family Chronicle native gating, bounded relics, persistence and controller routes."""
import json,sys,time,shutil
from oracle_protocol import call
from pathlib import Path
root=Path(__file__).resolve().parents[1];tag=sys.argv[1];profile=(root/'private'/f'sts2-chronicle-{tag}-profile').resolve();evidence=[]
log=root/'private'/f'chronicle-{tag}.out.log';deadline=time.monotonic()+140
while not log.exists() or 'Time to main menu' not in log.read_text(encoding='utf-8',errors='replace'):
    if time.monotonic()>deadline:raise TimeoutError('main menu')
    time.sleep(.5)
def send(command, **args):
    record=call(profile,dict(command=command,**args),timeout=90)
    reply=record['response']
    assert reply['ok'],reply
    evidence.append(dict(command=command,args=args,result=reply['result'],metadata=reply['metadata']))
    return reply['result']
def ready(turn=None):
    for _ in range(200):
        r=send('state')
        if r['phase']=='Play' and (turn is None or r['turn']==turn):return r
        time.sleep(.1)
    raise TimeoutError('play')
def start(cls):send('start',**{'class':cls,'traits':[],'quick':True});return ready()
def enter(room='Boss'):send('relic-clear');send('enter',room=room);return ready()
def play(card):
    r=send('play',card=card);time.sleep(.1);return r
def press(text):send('press',text=text)
def shot(name):
    time.sleep(.5);r=send('screenshot');shutil.copy2(r['path'],root/'private/sts2-evidence'/f'chronicle-{tag}-{name}.png')
def power(r,id):return next((p['amount'] for p in r['powers'] if p['id']=='POWER.'+id),0)
try:
    if send('chronicle-state')['snapshot'] is not None:send('abandon')
    r=send('chronicle-fixture',unlocked=False);assert not r['unlockedRelics'] and len(r['availableRelics'])==8,r
    start('knight');r=send('chronicle-eligibility');assert len(r['eligible'])==8 and all(not c['contaminated'] for c in r['native']),r
    info=send('relic-info');assert len(info['drops'])==7 and len(info['shops'])==8 and len(info['own'])==len(json.loads((root/'sheets'/'heir_relics.json').read_text(encoding='utf-8')))+2,info
    send('manor');state=send('manor-state');assert state['focusText']=='Name your family',state
    send('input',action='ui_down');send('input',action='ui_down');state=send('manor-state');assert state['focusText'].startswith('Family Chronicle'),state
    send('input',action='ui_select');state=send('manor-state');assert state['focusableLabels']==0 and any(b['text'].startswith('Locked:') and b['disabled'] for b in state['buttons']),state
    shot('locked-list');send('input',action='ui_select');r=send('chronicle-state');assert 'founding' in r['chronicle']['read'],r
    shot('founding');send('input',action='ui_cancel');send('input',action='ui_cancel');send('input',action='ui_cancel');assert not send('chronicle-state')['snapshot']==None
    send('abandon');r=send('chronicle-state');assert r['chronicle']['classes']['knight']['returns']==1,r
    r=send('chronicle-fixture',unlocked=True);assert len(r['chronicle']['unlocked'])==9 and len(r['unlockedRelics'])==3,r
    for cls in ['knight','mage','ranger']:
        start(cls);r=send('chronicle-eligibility');assert len(r['eligible'])==11,r
        info=send('relic-info');assert len(info['drops'])==10 and len(info['shops'])==11,info
        for key in ('guardian_knot','scholar_bookmark','trail_compass'):
            enter('Monster')
            send('relic-obtain',relic=key,shop=key=='guardian_knot')
            r=send('item-relic',relic=key,upgrade=False);assert r['verified']
            if key=='scholar_bookmark':
                send('enter',room='Monster');state=ready();assert len(state['hand'])==6 and r['bookmark'] in json.dumps(state['hand']),(r,state)
                send('enter',room='Monster');state=ready();assert len(state['hand'])==5,state  # Nothing was played, so nothing carries over.
        # Already acquired relics are correctly removed from this run's grab bag.
        # Begin another run before testing a combined acquisition/save snapshot.
        start(cls);enter();
        for key in ['guardian_knot','scholar_bookmark','trail_compass']:send('relic-obtain',relic=key)
        send('save');before=send('chronicle-state');send('resume');ready();after=send('chronicle-state');assert before==after,(before,after);assert len(send('relic-counters'))==3
        send('manor');press(next(b['text'] for b in send('manor-state')['buttons'] if b['text'].startswith('Family Chronicle')))
        press('NEW · Read: '+{'knight':'The oath outlives the armor','mage':'A journal with another page','ranger':'A path that stays open'}[cls])
        state=send('manor-state');assert not any('motto' in b['text'].lower() for b in state['buttons']),state
        shot(cls+'-victory-story');send('input',action='ui_cancel');shot(cls+'-unlocked-list')
        send('input',action='mega_view_exhaust_pile_and_tab_right');state=send('manor-state');assert state['scroll']>0,state
        send('input',action='ui_cancel');send('input',action='ui_cancel');assert not send('chronicle-state')['snapshot']==None
        shot(cls+'-banner');send('abandon');print(tag+': '+cls+' native unlock pool, reward/shop acquisition, bounded relics/save and Chronicle controller routes pass',flush=True)
finally:
    (root/'private/sts2-evidence'/f'chronicle-{tag}.json').write_text(json.dumps(evidence,indent=2),encoding='utf-8')
