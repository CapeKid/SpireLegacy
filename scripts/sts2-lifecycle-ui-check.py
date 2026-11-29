"""Chronicle read/motto and heir selection native routes in disposable labs."""
import hashlib,json,sys,time
from pathlib import Path
from oracle_protocol import call
root=Path(__file__).resolve().parents[1];profile=Path(sys.argv[1]).resolve();tag=sys.argv[2]
expected=hashlib.sha256((root/'sts2/bin/Release/net9.0/SpireLegacy.dll').read_bytes()).hexdigest()
output=root/'private/sts2-evidence'/f'lifecycle-ui-{tag}.json';evidence=[]
assert not output.exists()

def send(command,**args):
    record=call(profile,dict(command=command,**args),timeout=90,expected_hash=expected)
    evidence.append(record);output.parent.mkdir(exist_ok=True);output.write_text(json.dumps(evidence,indent=2),encoding='utf-8')
    reply=record['response'];assert reply['ok'],reply
    assert {m['id'] for m in reply['metadata']['mods']}-{'BaseLibCompatibilityHelper'}=={'BaseLib','SpireLegacy'}
    return reply['result']

def ready():
    deadline=time.monotonic()+40
    while send('state')['phase']!='Play':
        if time.monotonic()>deadline:raise TimeoutError('UI playable phase')
        time.sleep(.15)

send('chronicle-fixture',unlocked=True)
for cls,title,motto in [('knight','The oath outlives the armor','Unbroken Oath'),('mage','A journal with another page','Living Archive'),('ranger','A path that stays open','Open Trail')]:
    send('start',**{'class':cls,'quick':True,'traits':[],'seed':'SPIRELEGACY-LIFECYCLE-49'});ready()
    for upgraded in [False,True]:
        played=send('expansion-play',card=cls+'_strike',upgrade=upgraded)
        assert played['pile']=='Discard' and not played['tableNodePresent']
    initial=send('lifecycle-state');snapshot=initial['snapshot']
    eligibility=send('chronicle-eligibility');assert len(eligibility['eligible'])==10
    send('manor')
    button=next(b['text'] for b in send('manor-state')['buttons'] if b['text'].startswith('Family Chronicle'))
    send('press',text=button)
    button=next(b['text'] for b in send('manor-state')['buttons'] if b['text'].endswith(title) and not b['disabled'])
    send('press',text=button)
    assert send('manor-state')['focusText'].startswith('Use family motto:')
    send('input',action='ui_select')
    selected=send('lifecycle-state');assert selected['profile']==selected['persisted']
    assert selected['profile']['chronicle']['motto']==motto and cls+'_victory' in selected['profile']['chronicle']['read']
    assert selected['snapshot']==snapshot,'Menu changes altered frozen run'
    send('close');send('enter',room='Monster');ready()
    progressed=send('lifecycle-state')
    assert progressed['profile']==progressed['persisted'] and progressed['profile']['active']['floors']==progressed['snapshot']['floors'],'Chronicle save detached native room-progress hooks'
    send('save');send('resume');ready()
    restored=send('lifecycle-state');assert restored['profile']==restored['persisted'] and restored['profile']['chronicle']==selected['profile']['chronicle']
    assert restored['snapshot']['motto']==snapshot['motto'] and restored['snapshot']['chronicleRelics']==snapshot['chronicleRelics']
    send('abandon');send('select');send('manor')
    assert not any(c['name'].startswith('ManorHeir_') or c['text']=='Choose your next heir' for c in send('manor-audit')['controls'])
    send('close');before_picker=send('lifecycle-state')['profile'];send('manor-embark')
    assert sum(c['name'].startswith('SpireLegacyHeirOffer_') for c in send('manor-audit')['controls'])==3
    send('press',text='',index=1)
    send('input',action='ui_cancel')
    after_picker=send('lifecycle-state');assert after_picker['profile']==after_picker['persisted']==before_picker
    print(tag,cls,'paid cards, Chronicle controller/read/motto/frozen snapshot and heir-picker cancellation passed',flush=True)

# Observe progression at normal startup without entering a map point, playing a
# card or clearing a room. This is measurement, not an assertion of good balance.
started=send('start',**{'class':'knight','quick':False,'traits':[],'seed':'SPIRELEGACY-LIFECYCLE-49'})
before=send('lifecycle-state')['profile'];ended=send('abandon')
print(tag,'Normal-start immediate-abandon observation:',dict(room=started['room'],floor=started['floor'],gold=started['gold'],crowns=ended['crowns']-before['crowns']),flush=True)
