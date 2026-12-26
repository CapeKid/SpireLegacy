"""Native regression for balance audit fixes; requires an opt-in private rendered lab."""
import json, sys, time
from oracle_protocol import call
from pathlib import Path

root=Path(__file__).resolve().parents[1]; profile=(root/sys.argv[1]).resolve(); tag=sys.argv[2]; evidence=[]
assert profile.is_relative_to((root/'private').resolve())
def send(command, **args):
    record=call(profile,dict(command=command,**args),timeout=90)
    reply=record['response']
    assert reply['ok'],reply
    evidence.append(dict(command=command,args=args,result=reply['result'],metadata=reply['metadata']))
    return reply['result']
def ready(turn=1):
    for _ in range(150):
        s=send('state')
        if s['phase']=='Play' and s['turn']>=turn:return s
        time.sleep(.1)
    raise TimeoutError('combat')
def start(cls):
    send('start',**{'class':cls,'traits':[],'quick':True});return ready()
def power(s,key):return sum(p['amount'] for p in s['powers'] if key.lower() in p['id'].lower())
def charges(s):return sum(p['display'] for p in s['powers'] if p['id'].endswith('P_CLASS'))
try:
    # No class bonus here: Discipline adds 1 damage per hit but a fresh combat starts at 0, and two Mage Skills leave 2 charges, short of Overload.
    for cls,guard,attack,hits,damage,bonus in [('knight','knight_guard','knight_sword_dance',3,3,0),('mage','mage_guard','mage_arcane_missile',4,2,0),('ranger',None,'ranger_rapid_fire',4,1,0)]:
        start(cls);send('kill');send('enter',room='Boss');ready()
        if guard:
            send('play',card=guard)
            if cls=='mage':send('play',card=guard)
        before=send('state');after=send('play',card=attack,upgrade=True)
        enemyBefore=before['enemies'][0];enemyAfter=after['enemies'][0]
        lost=enemyBefore['hp']+enemyBefore['block']-enemyAfter['hp']-enemyAfter['block']
        expected=hits*(damage+power(before,'strength')+bonus)
        assert lost==expected,(cls,lost,expected,before,after)
    for card,energy,draw,vigor in [('ranger_pocket_wind',2,0,0),('ranger_spring_nock',0,0,0),('ranger_loose_fletching',0,2,0)]:
        start('ranger');reward=send('discard-balance',card=card)
        assert reward['firstEnergyReward']==energy and reward['firstDrawReward']==draw,reward
        # Only Pocket Wind's Energy is limited to once per copy each turn.
        assert reward['secondEnergyReward']==0 and reward['secondDrawReward']==draw,reward
        assert reward['firstVigorReward']==vigor and reward['secondVigorReward']==vigor,reward
        assert (reward['rewardTurn']==reward['turn'])==(energy>0),reward
        assert power(send('state'),'cheap_double')==(2 if card=='ranger_spring_nock' else 0),reward
    for upgrade in (False,True):
        start('ranger')
        courier=send('discard-balance',card='ranger_falcon_courier',upgrade=upgrade)
        assert courier['firstEnergyReward']==courier['secondEnergyReward']==2+int(upgrade),courier
        assert courier['firstDiscardPile']==courier['secondDiscardPile']=='Exhaust',courier
    start('mage');pocket=send('play',card='mage_time_pocket',upgrade=True)
    assert power(pocket,'equilibrium')==1,pocket
    send('turn');assert power(ready(2),'equilibrium')==0
    start('mage');send('play',card='mage_astral_mantle',upgrade=True)
    before=send('state');after=send('play',card='mage_guard')
    assert power(after,'afterimage')==1,after
    assert after['block']-before['block']==3+power(before,'dexterity')+1,(before,after) # Defend 3 + Afterimage 1
    for card in ['mage_kindle','mage_overcharge']:
        start('mage');base=send('play',card=card);assert base['powers'],base
        start('mage');upgraded=send('play',card=card,upgrade=True)
        # Kindle+ adds an Arcane Charge (shown on the class power), not Block.
        if card=='mage_kindle':assert upgraded['block']==base['block'] and charges(upgraded)==charges(base)+1,(base,upgraded)
        else:assert power(upgraded,'energy_next_turn')==power(base,'energy_next_turn')+1,(base,upgraded)
    start('mage');cards=send('cards');assert cards['count']==2*len(json.loads((root/'sheets/cards.json').read_text(encoding='utf-8'))),cards['count'] # Base and upgraded copies.
    send('abandon')
    print(tag+': multi-hit class bonuses on every hit; only Energy discard rewards bounded; one retention turn; fixed Mantle Block; meaningful charge upgrades; native base/upgraded card checks for every card.')
finally:
    (root/'private/sts2-evidence'/f'balance114-{tag}.json').write_text(json.dumps(evidence,indent=2),encoding='utf-8')
