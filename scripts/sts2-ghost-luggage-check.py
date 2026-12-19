"""Exercise Ghost Luggage through paid plays and real native turn boundaries."""
import json, os, sys, time
from pathlib import Path
from oracle_protocol import call
profile=Path(sys.argv[1]);records=[]
def send(command, **args):
 record=call(profile,dict(command=command,**args),timeout=150,expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])
 records.append(record)
 (profile/'ghost-luggage-receipts.json').write_text(json.dumps(records,indent=2),encoding='utf-8')
 assert record['response']['ok'],record
 return record['response']['result']
send('trait-speed',value=8)
# Owl Watch's turn-start Scry discards during the new turn; Ghost Luggage must not return that card the same turn, in either power order.
for up in [False,True]:
 for mode in ['foresight-first','luggage-first']:
  send('start',**{'class':'ranger','traits':[],'quick':True,'manorTier':0,'seed':'GHOST-LUGGAGE'})
  for _ in range(150):
   if send('state')['phase']=='Play':break
   time.sleep(.1)
  else:raise TimeoutError('Play phase')
  result=send('ghost-luggage',upgrade=up,mode=mode)
  print(up,mode,result,flush=True)
  assert result['scried']==1 and result['held']==5,result
  send('abandon')
for up in [False,True]:
 send('start',**{'class':'ranger','traits':[],'quick':True,'manorTier':0,'seed':'GHOST-LUGGAGE'})
 for _ in range(150):
  if send('state')['phase']=='Play':break
  time.sleep(.1)
 else:raise TimeoutError('Play phase')
 for mode in ['full','cancel','hand-cap','zero-cost','x-cost','played','flush-only','exhausted','wrong-copy','stale','stacked']:
  result=send('ghost-luggage',upgrade=up,mode=mode)
  print(up,mode,result,'passed',flush=True)
 send('abandon')
print('22 Ghost Luggage scenarios passed.')
