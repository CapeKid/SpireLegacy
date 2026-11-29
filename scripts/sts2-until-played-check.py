"""Tower Library and this-turn discounts last until the card is played, on the owned native game."""
import hashlib,json,sys,time
from pathlib import Path
from oracle_protocol import call
root=Path(__file__).resolve().parents[1];profile=Path(sys.argv[1]).resolve();tag=sys.argv[2]
assert profile.is_relative_to((root/'private').resolve())
output=root/'private/sts2-evidence'/f'until-played-{tag}.json';assert not output.exists()
expected=hashlib.sha256((root/'sts2/bin/Release/net9.0/SpireLegacy.dll').read_bytes()).hexdigest()
evidence=[]
def send(command,**args):
    record=call(profile,dict(command=command,**args),timeout=90,expected_hash=expected)
    evidence.append(record);output.parent.mkdir(parents=True,exist_ok=True)
    output.write_text(json.dumps(evidence,indent=2),encoding='utf-8')
    reply=record['response'];assert reply['ok'],reply
    return reply['result']
for upgrade in [False,True]:
    send('start',**{'class':'mage','manorTier':0,'traits':[],'quick':True,'seed':'SPIRELEGACY-UNTIL-PLAYED'})
    deadline=time.monotonic()+30
    while send('state')['phase']!='Play':
        assert time.monotonic()<deadline,'Combat startup timeout'
        time.sleep(.1)
    r=send('balance-probe',card='mage_tower_library',upgrade=upgrade)
    assert r['printed']==1 and r['retainedInHand'],r
    assert r['retainedCost']==0 and r['retainedSpent']==0 and r['afterRetainPlay']==1,r
    assert r['inkCost']==0 and r['inkSpent']==0 and r['afterInkPlay']==1,r
    print(tag,upgrade,r,flush=True)
send('abandon')
