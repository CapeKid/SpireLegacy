import json,os,sys,time
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'scripts'))
from oracle_protocol import call
profile=Path(sys.argv[1]);records=[]
sheet={c['id']:c for c in json.loads((Path(__file__).resolve().parents[1]/'sheets/cards.json').read_text(encoding='utf-8'))}
def send(command,**args):
 r=call(profile,dict(command=command,**args),timeout=90,expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256']);records.append(r)
 (profile/'issue186-receipts.json').write_text(json.dumps(records,indent=2))
 assert r['response']['ok'],r
 assert {m['id'] for m in r['response']['metadata']['mods']}-{'BaseLib','BaseLibCompatibilityHelper'} in ({'SpireLegacy'},{'SpireLegacyBeta'})
 return r['response']['result']
send('trait-speed',value=8)
for cls,title in [('knight','Sword Strike'),('mage','Spark Strike'),('ranger','Arrow Strike')]:
 for up in [False,True]:
  send('start',**{'class':cls,'traits':[],'quick':True,'manorTier':0,'seed':'STRIKE-NAMES-186'})
  for _ in range(150):
   if send('state')['phase']=='Play':break
   time.sleep(.1)
  r=send('card-resolution',card=cls+'_strike',upgrade=up,mode='normal')
  assert r['title']==title+('+' if up else ''),r
  assert 'Strike' in r['tags'] and r['modelId']=='CARD.SPIRELEGACY-C_'+cls.upper()+'_STRIKE',r
  assert r['cost']==1 and r['energyDelta']==-1 and r['damage'][0]==sheet[cls+'_strike']['damage']+(sheet[cls+'_strike']['upgradeDamage'] if up else 0) and r['saveRoundTrip'],r
  print(title,up,r['modelId'],r['tags'],'paid play and save passed',flush=True)
  send('abandon')
