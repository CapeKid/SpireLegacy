"""Lineage Strike power scaling, Motto+ Innate draw 1, and the reported Ranger loop closing, on the owned native game."""
import hashlib,json,sys,time
from pathlib import Path
from oracle_protocol import call
root=Path(__file__).resolve().parents[1];profile=Path(sys.argv[1]).resolve();tag=sys.argv[2]
assert profile.is_relative_to((root/'private').resolve())
output=root/'private/sts2-evidence'/f'lineage-loop-{tag}.json';assert not output.exists()
expected=hashlib.sha256((root/'sts2/bin/Release/net9.0/SpireLegacy.dll').read_bytes()).hexdigest()
evidence=[]
def send(command,**args):
    record=call(profile,dict(command=command,**args),timeout=90,expected_hash=expected)
    evidence.append(record);output.parent.mkdir(parents=True,exist_ok=True)
    output.write_text(json.dumps(evidence,indent=2),encoding='utf-8')
    reply=record['response'];assert reply['ok'],reply
    return reply['result']
for upgrade in [False,True]:
    for supported in [False,True]:
        send('start',**{'class':'ranger','manorTier':0,'traits':[],'quick':True,'seed':'SPIRELEGACY-LINEAGE-LOOP'})
        deadline=time.monotonic()+30
        while send('state')['phase']!='Play':
            assert time.monotonic()<deadline,'Combat startup timeout'
            time.sleep(.1)
        r=send('balance-probe',card='lineage_strike',upgrade=upgrade,supported=supported)
        powers=2 if supported else 0
        assert r['powersPlayed']==powers,r
        assert r['strikeCost']==1 and r['strikeSpent']==1,r
        assert r['damage']==(9 if upgrade else 6)+3*powers,r
        assert r['mottoInnate'] and r['mottoCost']==0 and r['mottoDraw']==1,r
        assert r['energyLeft']<1 and r['plays']<40,r
        print(tag,upgrade,supported,r,flush=True)
send('abandon')
