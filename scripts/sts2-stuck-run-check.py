"""Native: Manor Reset current heir (#223) is always offered, keeps progress and native saves, and abandons saves in place."""
import hashlib,json,sys,time
from pathlib import Path
from oracle_protocol import call
root=Path(__file__).resolve().parents[1];profile=Path(sys.argv[1]).resolve();tag=sys.argv[2] if len(sys.argv)>2 else 'stuck-run';records=[]
expected=hashlib.sha256((root/'sts2/bin/Release/net9.0/SpireLegacy.dll').read_bytes()).hexdigest()
output=root/'private/sts2-evidence'/('stuck-run-'+tag+'.json');assert not output.exists()
def send(command,**args):
    r=call(profile,dict(command=command,**args),timeout=90,expected_hash=expected);records.append(r)
    output.parent.mkdir(exist_ok=True);output.write_text(json.dumps(records,indent=2));assert r['response']['ok'],r
    return r['response']['result']
def ready():
    deadline=time.monotonic()+45
    while time.monotonic()<deadline:
        if send('state')['phase']=='Play':return
        time.sleep(.1)
    raise TimeoutError('Playable first map fight')
# The game drops an unreadable save, so the fixture is a real run save captured
# after one combat. Abandoning that run leaves a fresh family with no saves.
send('trait-speed',value=8)
send('start',**{'class':'knight','quick':True,'traits':[],'seed':'SPIRELEGACY-STUCK-RUN','manorTier':0});ready()
print(tag,'banner mid-climb',send('manor-banner-mid-climb'),flush=True)
send('crown-play',upgrade=False,win=True)
saved=send('manor-capture-run-save')
r=send('main-menu-abandon');settled=r['settledId'];assert r['hadSave'] and not r['saveRemains'] and not r['active'],r
result=send('manor-stuck-run',savedRun=saved)
assert all(result.values()) and set(result)=={'soloSaveKept','coOpSaveKept','otherProfileBackupKept','coOpRecordCleared',
    'cancelPreservedRecord','recheckedAtConfirmation','deadHeirCleared','emptyReset','progressPreserved','diagnostic'},result
for coop in (False,True):
    for confirm in (False,True):
        r=send('manor-abandon-in-place',savedRun=saved,coOp=coop,confirm=confirm)
        assert r['saveRemains']!=confirm and r['active']!=confirm,r
        print(tag,'abandon in place','co-op' if coop else 'solo','confirmed' if confirm else 'declined',r,flush=True)
r=send('manor-abandon-in-place',savedRun=saved,coOp=False,confirm=True,paidRunId=settled)
assert not r['saveRemains'] and not r['active'],r
print(tag,'abandon in place solo paid',r,flush=True)
print(tag,'reset-heir pass',flush=True)
