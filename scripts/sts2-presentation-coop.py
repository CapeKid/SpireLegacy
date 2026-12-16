"""#58 owner presentation and native shop callbacks in two private peers."""
import hashlib,json,sys,time,threading
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from oracle_protocol import call
root=Path(__file__).resolve().parents[1];host,guest=sys.argv[2:4];tag=sys.argv[4];port=int(sys.argv[5]);records=[];receipt_lock=threading.Lock()
output=root/'private/sts2-evidence'/('presentation-coop-'+tag+'.json');assert not output.exists()
expected=hashlib.sha256((root/'sts2/bin/Release/net9.0/SpireLegacy.dll').read_bytes()).hexdigest()
def send(profile,command,**args):
    r=call(Path(profile),dict(command=command,**args),timeout=90,expected_hash=expected)
    with receipt_lock:
        records.append(r);output.write_text(json.dumps(records,indent=2))
    assert r['response']['ok'],r
    return r['response']['result']
send(host,'coop-host',**{'class':'knight','traits':['small','nocolor'],'port':port,'manor':{}});send(host,'coop-ready')
guest_class='ranger' if 'ranger' in tag else 'mage'
send(guest,'coop-join',**{'class':guest_class,'traits':['large','colortrails'],'port':port,'manor':{}})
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
for profile in [host,guest]:
    actors=send(profile,'visual');assert len(actors)==2 and all(a['rigBones']==13 for a in actors),actors
    assert all(a['bannerIndex']==a['owner']%4 and a['emblemIndex']==(a['owner']+1)%4 for a in actors)
    looks={a['classId']:a for a in send(profile,'trait-appearance') if not a['room']}
    assert looks['knight']['gray'] and not looks['knight']['rainbow']
    assert looks[guest_class]['rainbow'] and not looks[guest_class]['gray']
with ThreadPoolExecutor(max_workers=2) as pool:
    list(pool.map(lambda p:send(p,'enter',room='RestSite'),[host,guest]))
for profile in [host,guest]:
    r=send(profile,'presentation-room-facing');print(tag,'rest facing',r,flush=True)
    if 'baseline' not in tag:assert all((s['nativeX']<0)==(s['spriteX']<0) for s in r),r
with ThreadPoolExecutor(max_workers=2) as pool:
    list(pool.map(lambda p:send(p,'enter',room='Shop'),[host,guest]))
for profile in [host,guest]:
    before=send(profile,'room-visual');assert len(before)==2 and all(a['rigBones']==13 for a in before),before
    assert {a['classId'] for a in before}=={'knight',guest_class}
    r=send(profile,'presentation-shop');assert r['bought'] and r['goldSpent']>0 and r['cardsAdded']==1
    print(tag,'shop response',r,flush=True)
    if 'baseline' not in tag:assert all(s['skillEvents']==(1 if s['owner']==r['owner'] else 0) for s in r['sprites']),r
send(host,'coop-abandon');print(tag,'owner presentation callbacks passed',flush=True)
