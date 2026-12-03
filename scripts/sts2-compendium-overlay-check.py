"""Native: the in-run heir name/traits overlay hides while the Compendium is open and returns after."""
import hashlib,json,sys,time
from pathlib import Path
from oracle_protocol import call
root=Path(__file__).resolve().parents[1];profile=Path(sys.argv[1]).resolve();records=[]
expected=hashlib.sha256((root/'sts2/bin/Release/net9.0/SpireLegacy.dll').read_bytes()).hexdigest()
def send(command,**args):
    r=call(profile,dict(command=command,**args),timeout=90,expected_hash=expected);records.append(r)
    assert r['response']['ok'],r
    return r['response']['result']
def ready():
    deadline=time.monotonic()+45
    while time.monotonic()<deadline:
        if send('state')['phase']=='Play':return
        time.sleep(.1)
    raise TimeoutError('Playable first map fight')
send('trait-speed',value=8)
for cls in ['knight','mage','ranger']:
    send('start',**{'class':cls,'quick':True,'traits':[],'seed':'SPIRELEGACY-COMPENDIUM-OVERLAY','manorTier':0});ready()
    library=send('pool-audit-library')
    assert library['runDetails']==2 and library['filtered']>0,library
    print(cls,'compendium hides run details and restores them: pass',flush=True)
