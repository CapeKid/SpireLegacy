"""In-game check: Toxic Cloud applies its sheet Poison to every enemy, base and upgraded, and the Poison ticks."""
import json,os,sys,time
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'scripts'))
from oracle_protocol import call
profile=Path(sys.argv[1]);records=[]
row={c['id']:c for c in json.loads((Path(__file__).resolve().parents[1]/'sheets/cards.json').read_text(encoding='utf-8'))}['mage_toxic_cloud']
def send(command,**args):
 r=call(profile,dict(command=command,**args),timeout=90,expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256']);records.append(r)
 (profile/'toxic-cloud-receipts.json').write_text(json.dumps(records,indent=2))
 assert r['response']['ok'],r
 return r['response']['result']
for up in [False,True]:
 send('start',**{'class':'mage','traits':[],'quick':True,'manorTier':2,'seed':'SPIRELEGACY-BALANCE-1'})
 for _ in range(300):
  if send('state')['phase']=='Play':break
  time.sleep(.1)
 r=send('balance-probe',card='mage_toxic_cloud',upgrade=up)
 amount=row['poison']+(row['upgradeMagic'] if up else 0)
 assert r['cost']==row['cost'] and r['initial'] and all(p==amount for p in r['initial']),r
 assert r['twoTurnDamage'][0]==2*amount-1,r
 print('Toxic Cloud',up,'Poison',r['initial'],'two-turn damage',r['twoTurnDamage'],'passed',flush=True)
 send('abandon')
