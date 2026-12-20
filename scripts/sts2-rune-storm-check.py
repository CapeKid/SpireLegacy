"""Rune Storm deals its damage on the 5th card played (native Panache); Rune Storm+ on every 4th. Pass a private lab profile."""
import hashlib,json,sys,time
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
magic=next(r for r in json.loads((root/'sheets/cards.json').read_text()) if r['id']=='mage_rune_storm')['magic']
for upgrade in [False,True]:
    send('start',**{'class':'mage','traits':[],'quick':True,'manorTier':0,'seed':'RUNE-STORM'});ready()
    send('enter',room='Monster');ready()
    hits=send('balance-probe',card='mage_rune_storm',upgrade=upgrade)['damageBySkill']
    # Damage is cumulative across the 5 probe cards: only the first trigger falls inside the window.
    trigger=2 if upgrade else 3
    for i,damage in enumerate(hits):
        assert all(d==(magic if i>=trigger else 0) for d in damage),(upgrade,hits)
    print('rune storm',upgrade,'damage after each card',hits,'passed',flush=True)
send('abandon')
print('Rune Storm triggers on the 4th card and Rune Storm+ on the 3rd.')
