"""Native: Manor stuck-run recovery blocks on real saves and clears solo or co-op records that have none."""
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
send('crown-play',upgrade=False,win=True)
saved=send('manor-capture-run-save')
r=send('main-menu-abandon');assert r['hadSave'] and not r['saveRemains'] and not r['active'],r
result=send('manor-stuck-run',savedRun=saved)
assert all(result.values()) and set(result)=={'cleared','currentSaveProtected','coOpSaveProtected','otherProfileBackupProtected',
    'coOpRecordCleared','cancelPreservedRecord','recheckedAtConfirmation','progressPreserved'},result
print(tag,'stuck-run recovery pass',flush=True)
