"""Native: repeat the run and main menu preloads; the engine must survive them (Godot C# wrapper race)."""
import json,os,sys
from pathlib import Path
from oracle_protocol import call
profile=Path(sys.argv[1]).resolve()
cls=os.environ.get('PRELOAD_CLASS','knight');fix=os.environ.get('PRELOAD_FIX','1')=='1';exclude=os.environ.get('PRELOAD_EXCLUDE_MOD','0')=='1'
batches=int(os.environ.get('PRELOAD_BATCHES','4'));done=0
def send(command,**args):
    r=call(profile,dict(command=command,**args),timeout=120,expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])['response']
    assert r['ok'],r
    return r['result']
send('trait-speed',value=8)
send('preload-options',fix=fix,excludeMod=exclude)
send('start',**{'class':cls,'traits':[],'quick':False,'manorTier':0,'seed':'PRELOAD-RACE'})
for done in range(10,batches*10+1,10):
    r=send('preload-stress',**{'class':cls},rounds=10,fix=fix,excludeMod=exclude)
    print(cls,'fix='+str(fix),'withoutModFiles='+str(exclude),'reloads',done,str(r['ms'])+'ms',flush=True)
