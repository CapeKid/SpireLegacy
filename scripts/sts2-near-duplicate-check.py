"""Pursuit Volley, Banner Volley, Banner Charge and Birthright play as redesigned, on the owned native game."""
import hashlib,json,sys,time
from pathlib import Path
from oracle_protocol import call
root=Path(__file__).resolve().parents[1];profile=Path(sys.argv[1]).resolve();tag=sys.argv[2]
assert profile.is_relative_to((root/'private').resolve())
output=root/'private/sts2-evidence'/f'near-duplicates-{tag}.json';assert not output.exists()
expected=hashlib.sha256((root/'sts2/bin/Release/net9.0/SpireLegacy.dll').read_bytes()).hexdigest()
evidence=[]
def send(command,**args):
    record=call(profile,dict(command=command,**args),timeout=90,expected_hash=expected)
    evidence.append(record);output.parent.mkdir(parents=True,exist_ok=True)
    output.write_text(json.dumps(evidence,indent=2),encoding='utf-8')
    reply=record['response'];assert reply['ok'],reply
    return reply['result']
def probe(cls,card,upgrade):
    send('start',**{'class':cls,'manorTier':0,'traits':[],'quick':True,'seed':'SPIRELEGACY-NEAR-DUPLICATES'})
    deadline=time.monotonic()+30
    while send('state')['phase']!='Play':
        assert time.monotonic()<deadline,'Combat startup timeout'
        time.sleep(.1)
    r=send('balance-probe',card=card,upgrade=upgrade);print(tag,cls,card,upgrade,json.dumps(r),flush=True);return r
for up in [False,True]:
    first,second=probe('ranger','ranger_pursuit_volley',up)['plays']
    hits=3 if up else 2  # 1 damage per hit; upgrade adds a hit, marked bonus +2 per hit
    assert first['damage'][0]==1*hits and first['vulnerable'][0]>=1,first
    assert second['damage'][0]==hits*int((1+2)*1.5),second
    first,second=probe('knight','banner_volley',up)['plays']
    hit=7 if up else 5
    # 1.0.84: Knight line grants 3 Vigor, spent by the next Attack; an AoE Attack adds it to every target.
    assert first['strengthAfter']==first['strengthBefore'] and second['strengthAfter']==second['strengthBefore'],(first,second)
    assert all(d==hit for d in first['damage']) and all(d==hit+3 for d in second['damage']),(first,second)
    r=probe('knight','knight_banner_charge',up);first=r['plays'][0]
    assert all(d==(6 if up else 4) for d in first['damage']) and all(v==2 for v in first['vulnerable']) and first['strengthAfter']==first['strengthBefore'],first
    # 2.0.22: 12 base (16 upgraded) plus a class bonus; the oracle primes the second copy with 2 Discipline or Charges.
    # Knight: +3 per Discipline, and each Discipline also adds 1 per hit; no Block.
    base=16 if up else 12
    plays=probe('knight','birthright',up)['plays']
    assert plays[1]['chargesBefore']==2,plays
    assert all(p['damage'][0]==base+4*p['chargesBefore'] and p['blockGained']==0 for p in plays),plays
    plays=probe('mage','birthright',up)['plays']
    assert plays[1]['chargesBefore']>=2 and all(p['damage'][0]==base+min(15,3*p['chargesBefore']) for p in plays),plays
    # Ranger: hits ALL enemies, +3 per other Attack this turn (the first copy counts for the second).
    plays=probe('ranger','birthright',up)['plays']
    assert plays[1]['attacksBefore']>=1 and all(d==base+min(9,3*p['attacksBefore']) for p in plays for d in p['damage']),plays
send('abandon')
