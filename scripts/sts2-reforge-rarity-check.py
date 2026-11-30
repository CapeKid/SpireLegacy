import json, os, sys, time
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'scripts'))
from oracle_protocol import call
profile=Path(sys.argv[1])
def send(command, **args):
    response=call(profile,dict(command=command,**args),timeout=90,expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])['response']
    assert response['ok'],response
    return response['result']
parity=send('pool-parity')
expected=(20,38,27) if 'beta' in profile.name else (20,36,26)
assert len(parity['heirs'])==3
for pool in parity['heirs']:
    assert tuple(pool[r] for r in ['common','uncommon','rare'])==expected,pool
    assert pool['total']==pool['unique'],pool
print('All three reward pools have the expected rarity counts.',flush=True)
send('trait-speed',value=8)
send('start', **{'class':'knight','traits':[],'quick':True,'manorTier':0,'seed':'SPIRELEGACY-CARDS-52'})
for _ in range(150):
    if send('state')['phase']=='Play':
        break
    time.sleep(.15)
else:
    raise TimeoutError('Run did not reach Play')
for upgraded in [False, True]:
    result=send('card-resolution',card='knight_reforge',upgrade=upgraded,mode='normal')
    assert (result['cost'],result['blockDelta'],result['hand'],result['pile'])==(1,5 if upgraded else 3,3,'Discard'),result
    assert result['saveRoundTrip'] and result['conserved'],result
    print(json.dumps(result),flush=True)
send('abandon')
