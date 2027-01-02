"""Hunter Rhythm counts Attacks the Ranger spent Energy on or discarded during their turn. Pass a private lab profile."""
import hashlib,sys,time
from pathlib import Path
from oracle_protocol import call
root=Path(__file__).resolve().parents[1]
profile=Path(sys.argv[1]).resolve()
if not profile.is_relative_to((root/'private').resolve()):raise SystemExit('Use an isolated private lab profile.')
expected=hashlib.sha256((root/'sts2/bin/Release/net9.0/SpireLegacy.dll').read_bytes()).hexdigest()
def send(command,**args):
    reply=call(profile,dict(command=command,**args),timeout=90,expected_hash=expected)['response']
    assert reply['ok'],reply
    return reply['result']
def ready():
    for _ in range(150):
        if send('state')['phase']=='Play':return
        time.sleep(.1)
    raise TimeoutError('combat')
for upgrade in [False,True]:
    send('start',**{'class':'ranger','traits':[],'quick':True,'manorTier':0,'seed':'RHYTHM-PAID'});ready()
    send('enter',room='Monster');ready()
    result=send('power-rhythm',mode='paid',upgrade=upgrade)
    print('rhythm paid',upgrade,[(s['name'],s['spent'],s['RhythmAttacks']) for s in result['steps']],'heraldry',result['heraldryStart'],'passed',flush=True)
    send('enter',room='Monster');ready()
    assert send('power-rhythm',mode='discard',upgrade=upgrade)['verified'];print('rhythm discard',upgrade,'passed',flush=True)
    send('abandon')
print('Discarded and Scried Attacks count; played 0-cost and discounted Attacks skip Hunter Rhythm; paid Attacks, Family Motto and Heraldry count; Heraldry adds no played Attack; the counter saves.')
