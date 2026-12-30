"""An enemy killed by Old Grudges mid-card must not interrupt a card that debuffs ALL enemies."""
import hashlib,json,sys,time
from pathlib import Path
from oracle_protocol import call
root=Path(__file__).resolve().parents[1]
profile=Path(sys.argv[1]).resolve()
expected=hashlib.sha256((root/'sts2/bin/Release/net9.0/SpireLegacy.dll').read_bytes()).hexdigest()
records=[]
def send(command,**args):
    record=call(profile,dict(command=command,**args),timeout=90,expected_hash=expected)
    records.append(record)
    (profile/'enemy-death-receipts.json').write_text(json.dumps(records,indent=2))
    reply=record['response'];assert reply['ok'],reply
    return reply['result']
# Cards with a direct Weak or Vulnerable line on ALL enemies. Withering Cloud's charge bonus is zero here.
cards=[c for c in json.loads((root/'sheets/cards.json').read_text(encoding='utf-8')) if c['aoe'] and (c['weak'] or c['vulnerable'])]
assert 'mage_frost_ring' in [c['id'] for c in cards]
for index,card in enumerate(cards):
    for upgraded in [False,True]:
        cls=card['classId'] if card['classId'] in ('knight','mage','ranger') else 'mage'
        send('start',**{'class':cls,'traits':[],'quick':True,'manorTier':0,'ascension':0,'seed':f'ENEMY-DEATH-{index}'})
        for _ in range(150):
            if send('state')['phase']=='Play':break
            time.sleep(.1)
        else:raise TimeoutError('combat')
        result=send('enemy-death-mid-card',card=card['id'],upgrade=upgraded)
        print(result)
        send('abandon')
print(f'{len(cards)} cards that debuff ALL enemies finished when Old Grudges killed one mid-card.')
