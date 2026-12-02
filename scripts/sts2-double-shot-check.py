"""Double Shot at 0 base damage still resolves both hits, so Strength applies; pass a private lab profile."""
import json,time,sys
from oracle_protocol import call
from pathlib import Path
root=Path(__file__).resolve().parents[1];profile=(root/sys.argv[1]).resolve()
if not profile.is_relative_to((root/"private").resolve()): raise SystemExit("Use an isolated private lab profile.")
def send(command, **args):
    reply=call(profile,dict(command=command,**args),timeout=90)['response']
    assert reply['ok'],reply
    return reply['result']
def ready():
    for _ in range(150):
        s=send('state')
        if s['phase']=='Play':return s
        time.sleep(.1)
    raise TimeoutError('combat')
def shot(upgrade,strength):
    send('start',**{'class':'ranger','traits':[],'quick':True});ready();send('enter',room='Boss');ready()
    if strength:send('play',card='knight_king_s_ransom')  # 2 Strength
    before=send('trait-guard',amount=100)['enemies'][0]['block']
    after=send('play',card='double',upgrade=upgrade)['enemies'][0]['block']
    send('abandon');return before-after
for upgrade in [False,True]:
    base=2 if upgrade else 1
    plain=shot(upgrade,False);strong=shot(upgrade,True)
    assert plain==2*base,(upgrade,plain)
    assert strong==2*(base+2),(upgrade,strong)
    print('double shot',upgrade,'plain',plain,'with 2 Strength',strong,'passed',flush=True)
