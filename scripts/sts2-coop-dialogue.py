"""#246 co-op dialogue lines and #247 teammate card-count tint in two private peers."""
import hashlib,json,sys,time,threading
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from oracle_protocol import call
root=Path(__file__).resolve().parents[1];host,guest=sys.argv[2:4];tag=sys.argv[4];port=int(sys.argv[5]);records=[];receipt_lock=threading.Lock()
output=root/'private/sts2-evidence'/('dialogue-coop-'+tag+'.json');assert not output.exists()
expected=hashlib.sha256((root/'sts2/bin/Release/net9.0/SpireLegacy.dll').read_bytes()).hexdigest()
ALIVE,DEAD,EVENT="The family is waiting.","The line endures...","This heir isn't finished yet."
def send(profile,command,**args):
    r=call(Path(profile),dict(command=command,**args),timeout=90,expected_hash=expected)
    with receipt_lock:
        records.append(r);output.write_text(json.dumps(records,indent=2))
    assert r['response']['ok'],r
    return r['response']['result']
def both(command,**args):
    with ThreadPoolExecutor(max_workers=2) as pool:return list(pool.map(lambda p:send(p,command,**args),[host,guest]))
guest_class='ranger' if 'ranger' in tag else 'mage'
send(host,'coop-host',**{'class':'knight','traits':[],'port':port,'manor':{}});send(host,'coop-ready')
send(guest,'coop-join',**{'class':guest_class,'traits':[],'port':port,'manor':{}})
deadline=time.monotonic()+45
while True:
    a,b=[send(p,'coop-state') for p in [host,guest]]
    if a['session'] and a['session']==b['session'] and len(a['lobby'])==len(b['lobby'])==2:break
    if time.monotonic()>deadline:raise TimeoutError('Authenticated lobby')
    time.sleep(.2)
send(guest,'coop-ready');time.sleep(12);send(host,'coop-vote');send(guest,'coop-vote')
deadline=time.monotonic()+45
while True:
    a,b=[send(p,'coop-state') for p in [host,guest]]
    if a['players'] and a['players']==b['players'] and all(p['phase']=='Play' for p in a['players']):break
    if time.monotonic()>deadline:raise TimeoutError('Native peer synchronization')
    time.sleep(.2)
# #247: every client tints each Heir teammate's card-count icon with that teammate's class accent.
seen={}
for profile in [host,guest]:
    panels=send(profile,'teammate-card-count');print(tag,'card-count',panels,flush=True)
    assert len(panels)==2,panels
    assert {p['classId'] for p in panels}=={'knight',guest_class},panels
    assert all(p['tint']==p['expected'] for p in panels),panels
    for p in panels:seen.setdefault(p['owner'],set()).add(p['tint'])
assert all(len(t)==1 for t in seen.values()) and len({next(iter(t)) for t in seen.values()})==2,seen
# Event first: leaving a combat through the debug room entry desyncs the peers.
# #246: a lethal event option shows the Heir's warning and is not chosen.
both('enter',room='Event')
for profile in [host,guest]:
    r=send(profile,'coop-lethal-event');print(tag,'lethal event',r,flush=True)
    assert r['players']==2 and r['text']==EVENT and r['chosen']==0,r
# #246: end-turn pings, living then defeated, read on the sender and the teammate.
both('enter',room='Monster')
host_owner=next(p['owner'] for p in send(host,'teammate-card-count') if p['classId']=='knight')
for dead,line in [(False,ALIVE),(True,DEAD)]:
    if dead:hp=[r['before'] for r in both('coop-set-hp',owner=host_owner,hp=0)]
    send(host,'coop-end-turn-ping');time.sleep(1.5)
    for profile in [host,guest]:
        bubbles=[b for b in send(profile,'coop-ping-bubbles') if b['owner']==host_owner]
        print(tag,'ping','dead' if dead else 'alive',profile==host and 'host' or 'guest',bubbles,flush=True)
        assert len(bubbles)==1 and bubbles[0]['dead']==dead and bubbles[0]['text']==line,bubbles
    if dead:both('coop-set-hp',owner=host_owner,hp=hp[0])
send(host,'coop-abandon');print(tag,'co-op dialogue and card-count tint passed',flush=True)
