"""In-game check: Withering Cloud (mage_toxic_cloud) applies its sheet Vulnerable to every enemy plus 1 per Arcane Charge (up to 2), base and upgraded."""
import json,os,sys,time
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'scripts'))
from oracle_protocol import call
profile=Path(sys.argv[1]);records=[]
row={c['id']:c for c in json.loads((Path(__file__).resolve().parents[1]/'sheets/cards.json').read_text(encoding='utf-8'))}['mage_toxic_cloud']
assert row['special']=='charge_vulnerable' and row['specialAmount']==1 and row['poison']==0,row
def send(command,**args):
 r=call(profile,dict(command=command,**args),timeout=90,expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256']);records.append(r)
 (profile/'toxic-cloud-receipts.json').write_text(json.dumps(records,indent=2))
 assert r['response']['ok'],r
 return r['response']['result']
for up in [False,True]:
 for charges in [0,1,6]:
  send('start',**{'class':'mage','traits':[],'quick':True,'manorTier':2,'seed':'SPIRELEGACY-BALANCE-1'})
  for _ in range(300):
   if send('state')['phase']=='Play':break
   time.sleep(.1)
  r=send('balance-probe',card='mage_toxic_cloud',upgrade=up,charges=charges)
  amount=row['vulnerable']+(row['upgradeMagic'] if up else 0)+min(2,charges*row['specialAmount'])
  assert r['cost']==row['cost']==r['energySpent'] and r['initial'] and all(v==amount for v in r['initial']),(amount,r)
  assert r['rules'].endswith('Apply 1 additional Vulnerable for each Arcane Charge you have, up to 2.'),r
  print('Withering Cloud',up,'charges',charges,'Vulnerable',r['initial'],'passed',flush=True)
  send('abandon')
