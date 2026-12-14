"""Dedicated Ancient rewards and actual base/upgraded plays in isolated owned labs."""
import json,sys,time,shutil
from oracle_protocol import call
from pathlib import Path
root=Path(__file__).resolve().parents[1];tag=sys.argv[1];profile=(root/'private'/f'sts2-ancient-{tag}-profile').resolve();evidence=[]
deadline=time.monotonic()+140;log=root/'private'/f'ancient-{tag}.out.log'
while not log.exists() or 'Time to main menu' not in log.read_text(encoding='utf-8',errors='replace'):
    if time.monotonic()>deadline:raise TimeoutError('main menu')
    time.sleep(.5)
def send(command, **args):
    record=call(profile,dict(command=command,**args),timeout=90)
    reply=record['response']
    assert reply['ok'],reply
    evidence.append(dict(command=command,args=args,result=reply['result'],metadata=reply['metadata']))
    return reply['result']
def ready():
    for i in range(200):
        state=send('state')
        if state['phase']=='Play':return state
        time.sleep(.1)
    raise TimeoutError('play')
def start(cls):
    send('start',**{'class':cls,'traits':[],'quick':True});ready();send('enter',room='Boss');return ready()
try:
    for cls in ['knight','mage','ranger']:
        start(cls);counts=send('pool-parity')
        pools=[r for r in counts['heirs'] if cls.upper() in r['pool']]
        assert len(pools)==1 and pools[0]['ancient']==2 and pools[0]['ordinary'] in [87,90],pools  # 82 or 85 solo cards plus 5 co-op cards
        rewards=send('ancients');assert rewards['ancientChecks']==90,rewards
        shot=send('screenshot');shutil.copy2(shot['path'],root/'private/sts2-evidence'/f'ancient-{tag}-{cls}-tome.png')
    powers={c['id']:c['power'] for c in json.loads((root/'sheets/cards.json').read_text(encoding='utf-8'))}
    for row in json.loads((root/'sheets/ancient_cards.json').read_text()):
        cls=row['classId'];key=row['cardId']
        for up in [False,True]:
            start(cls);result=send('ancient-play',card=key,upgrade=up);played=result['played']
            assert played['saveRoundTrip'] and not played['tableNodePresent'] and played['energyChange']==-played['cost'],played
            assert played['pile']!='Hand' and result['details']['power']==powers[key],result
            print(tag+': '+key+('+' if up else '')+' '+json.dumps(result['details']),flush=True)
            print(tag+': '+key+('+' if up else '')+' paid play/rule/drawback/save passed',flush=True)
    send('abandon')
finally:
    (root/'private/sts2-evidence'/f'ancient-{tag}.json').write_text(json.dumps(evidence,indent=2),encoding='utf-8')
