"""All obtainable cards: actual paid play, identity/pile conservation and edge cases."""
import hashlib,json,sys,time
from pathlib import Path
from obtainable import obtainable_ids
from oracle_protocol import call
root=Path(__file__).resolve().parents[1];profile=Path(sys.argv[1]);tag=sys.argv[2]
expected=hashlib.sha256((root/'sts2/bin/Release/net9.0/SpireLegacy.dll').read_bytes()).hexdigest();records=[]
out=root/'private/sts2-evidence'/('card-resolution-'+tag+'.json');assert not out.exists()
stream=out.with_suffix('.jsonl');assert not stream.exists()
def send(command,**args):
    r=call(profile,dict(command=command,**args),timeout=90,expected_hash=expected);records.append(r)
    with stream.open('a',encoding='utf-8') as f:f.write(json.dumps(r)+'\n')
    if command=='abandon' or not r['response']['ok']:out.write_text(json.dumps(records,indent=2))
    assert r['response']['ok'],r
    return r['response']['result']
def ready():
    deadline=time.monotonic()+45
    while time.monotonic()<deadline:
        if send('state')['phase']=='Play':return
        time.sleep(.02)
    raise TimeoutError('Native play phase')
current={'cls':None}
reactions={r['id']:r for r in json.loads((root/'sheets/class_reactions.json').read_text())}
def start(cls):
    current['cls']=cls
    send('start',**{'class':cls,'traits':[],'quick':True,'seed':'SPIRELEGACY-CARDS-52','manorTier':0})
    if cls=='ironclad':send('enter',room='Monster')
    ready()
def play(row,up,mode='normal'):
    send('enter',room='Monster');ready()
    result=send('card-resolution',card=row['id'],upgrade=up,mode=mode)
    if mode=='normal' and not row['id'].startswith('native:') and row['power']=='none':
        amount=lambda key:row[key]+(row['upgradeMagic'] if up and row[key]>0 and key!='hpLoss' else 0)
        heal=amount('heal')
        # Battlefield Recovery heals 3 per card it Exhausts; the sweep's selector picks 1 (2.0.1).
        if row['special']=='exhaust_recover':heal=3*min(1,row['specialAmount']+(row['upgradeSpecial'] if up else 0))
        assert result['hpDelta']==min(20+row['hpLoss'],heal)-row['hpLoss'],result
        # The oracle plays X-cost cards at X = 3.
        xvalue=3 if row.get('xCost') else 0
        if row.get('xCost'):assert result['energyDelta']==-3,result
        damage=row['damage']+(row['upgradeDamage'] if up else 0)
        if row['special'] in ['block_damage','chain_damage','chain_volley']:damage=0
        if row['special']=='exhaust_damage':damage+=row['specialAmount']+(row['upgradeSpecial'] if up else 0)
        if row['special'] in ('full_hp_bonus','unhurt_bonus'):damage+=row['specialAmount']+(row['upgradeSpecial'] if up else 0)
        # Snipe discards the fixture's three other hand cards.
        if row['special']=='hand_shot':damage+=3*(row['specialAmount']+(row['upgradeSpecial'] if up else 0))
        if row['special']=='thunder_splash':
            splash=row['specialAmount']+(row['upgradeSpecial'] if up else 0)
            assert result['damage']==[damage]+[splash]*(len(result['damage'])-1),result
        else:
            hits=row['hits']+(row.get('upgradeHits',0) if up else 0)+row.get('xHits',0)*xvalue
            # Ranger Birthright hits ALL enemies through its class reaction.
            aoe=row['aoe'] or (row['id']=='birthright' and current['cls']=='ranger')
            assert sum(result['damage'])==damage*hits*(len(result['damage']) if aoe else 1),result
        block=(row['block']+(row['upgradeBlock'] if up else 0))*(xvalue if row.get('xCost') else 1)
        if row['special']=='double_block':block*=2
        if row['special']=='exhaust_block':block+=row['specialAmount']+(row['upgradeSpecial'] if up else 0)
        if row['special']=='exhaust_nonattacks':block+=(row['specialAmount']+(row['upgradeSpecial'] if up else 0))*(3+amount('draw')-amount('discard'))
        # Memory Prism returns the fixture's Guard, a Skill.
        if row['special']=='memory_prism':block+=row['specialAmount']+(row['upgradeSpecial'] if up else 0)
        # Knight class reactions on shared family cards add Block (1.0.77).
        reaction=reactions.get(row['id'])
        if reaction and current['cls']=='knight' and 'Block' in reaction.get('knight',''):block+=reaction['knightAmount']+(reaction['knightUpgrade'] if up else 0)
        # Arrow for Arrow answers the target's live intent; retain-rework checks the exact amount.
        if row['special']=='intent_block':assert result['blockDelta']>=0,result
        else:assert result['blockDelta']==block,result
        # guard_strength pays only when Block was already up (the 'guarded' mode below).
        if row['special']=='guard_strength':assert result['strengthDelta']==row['strength'],result
    if mode=='normal' and row.get('upgradeNoExhaust'):assert result['pile']==('Discard' if up else 'Exhaust'),result
    return result
cards=json.loads((root/'sheets/cards.json').read_text())
# Co-op cards target another player; a solo oracle run cannot play them.
coop={r['cardId'] for r in json.loads((root/'sheets/coop_cards.json').read_text())};cards=[r for r in cards if r['id'] not in coop]
live=obtainable_ids();cards=[r for r in cards if r['id'] in live]
send('trait-speed',value=8)
if 'zero' in tag:
    for cls in ['knight','mage','ranger']:
        row=next(r for r in cards if r['classId']==cls and r['aoe'] and r['damage']>0 and r['hpLoss']==0)
        for up in [False,True]:start(cls);play(row,up,'replay-lethal')
    for up in [False,True]:start('ironclad');play({'id':'native:Thunderclap'},up,'replay-lethal')
    send('abandon');print(tag+': area replay after killing all enemies and native Thunderclap control pass',flush=True);sys.exit(0)
if 'extras' in tag:
    start('knight');send('nimble-eligibility')
    for key in ['knight_guard','knight_reinforce','knight_salvage_guard','knight_cast_off','mage_guard','ranger_guard','ranger_watch_the_wind']:
        for up in [False,True]:
            start(key.split('_')[0]);send('nimble-play',card=key,upgrade=up)
    for row in cards:
        if not (row['retain'] or row['ethereal'] or row['innate'] or row.get('upgradeRetain') or row.get('upgradeInnate')):continue
        for up in [False,True]:
            start(row['classId']);send('card-flush',card=row['id'],upgrade=up)
            send('enter',room='Monster');ready();send('card-flush-next',card=row['id'])
    for cls in ['knight','mage','ranger','ironclad']:
        start(cls)
        play({'id':'native:StrikeIronclad' if cls=='ironclad' else cls+'_strike'},False,'auto-empty')
    send('abandon');print(tag+': Nimble, native flush/growth reset and missing-target autoplay checks pass',flush=True);sys.exit(0)
if 'choices' in tag:
    for cls in ['knight','mage','ranger']:
        for special in ['scry','exhaust_one']:
            row=next(r for r in cards if r['special']==special)
            for up in [False,True]:
                for decline in ([False,True] if special=='scry' else [False]):
                    start(cls);choice=send('card-choice-boundary',card=row['id'],upgrade=up,decline=decline)
                    send('resume');ready();assert send('card-deck-identity')==choice['deck']
    for up in [False,True]:
        start('ironclad');choice=send('card-choice-boundary',card='native:BurningPact',upgrade=up)
        send('resume');assert send('card-deck-identity')==choice['deck']
    send('abandon');print(tag+': legal held/declined native choices, actual saved deck and resume checks pass',flush=True);sys.exit(0)
if 'controls' in tag:
    for key in ['StrikeIronclad','TwinStrike','Thunderclap','BurningPact','Hemokinesis']:
        for up in [False,True]:
            for mode in (['self-death'] if key=='Hemokinesis' else ['empty','full','replay','save-copy','dupe']):
                start('ironclad');play({'id':'native:'+key},up,mode)
    send('abandon');print(tag+': 42 native control edge plays pass',flush=True);sys.exit(0)
if 'edges' in tag:
    representative={}
    for row in cards:
        if row['special']!='none':representative.setdefault(row['special'],row)
    for row in representative.values():
        start(row['classId'])
        for up in [False,True]:
            for mode in ['empty','full','discount','save-copy','dupe']:play(row,up,mode)
    for key in ['knight_strike','mage_guard','ranger_rapid_fire','knight_blood_price','mage_blood_to_mana','ranger_barbed_arrow']:
        row=next(r for r in cards if r['id']==key);start(row['classId'])
        for up in [False,True]:
            modes=['replay'] if not row['hpLoss'] else ['self-death']
            if row['type']=='ATTACK':modes+=['invalid'] if not row['aoe'] and row['special']!='random_attack' else []
            if row['damage']>0:modes+=['lethal']
            for mode in modes:
                start(row['classId'])
                play(row,up,mode)
    if 'model' in tag:
        send('abandon');print(tag+': all mod effect-family and target edge cases pass',flush=True);sys.exit(0)
    start('ironclad')
    for key in ['StrikeIronclad','TwinStrike','Thunderclap','BurningPact','Hemokinesis']:
        for up in [False,True]:
            for mode in (['self-death'] if key=='Hemokinesis' else ['empty','full','replay','save-copy','dupe']):
                start('ironclad')
                play({'id':'native:'+key},up,mode)
    send('abandon');print(tag+': native effect-family edge cases and vanilla controls pass',flush=True);sys.exit(0)
if 'guarded' in tag:
    # Already-have-Block specials, checked against Block from before the card's own Block (2.0.3).
    # guard_discipline (Tower Guard) checks its Block and pile here; its Discipline is covered by the discipline suite.
    guarded=[r for r in cards if r['special'] in ('guard_block','guard_strength','guard_discipline')];assert guarded
    for row in guarded:
        for up in [False,True]:
            start(row['classId']);r=play(row,up,'guarded');extra=row['specialAmount']+(row['upgradeSpecial'] if up else 0)
            assert r['blockDelta']==row['block']+(row['upgradeBlock'] if up else 0)+(extra if row['special']=='guard_block' else 0),r
            assert r['strengthDelta']==row['strength']+(extra if row['special']=='guard_strength' else 0),r
            assert r['pile']==('Exhaust' if row['exhaust'] else 'Discard'),r
            print(tag,row['id'],'upgraded' if up else 'base','pass',flush=True)
    send('abandon');print(tag+': already-have-Block specials pass',flush=True);sys.exit(0)
# Smoke: 15 cards with special effects (or Strikes) per class, 45 in total.
if 'smoke' in tag:cards=[r for cls in ['knight','mage','ranger'] for r in [r for r in cards if r['classId']==cls and (r['special']!='none' or r['id'].endswith('_strike'))][:15]]
pools=json.loads((root/'sheets/card_pools.json').read_text())+json.loads((root/'sheets/branch_cards.json').read_text())
shared={r['cardId'] for r in pools if r['scope']=='shared'}
# Each obtainable card plays once, as its own class; shared cards with class lines play as all three classes.
if '-all-' in tag:shared&=set(reactions)
total=0
for cls in [c for c in ['knight','mage','ranger'] if not tag.endswith(('-knight','-mage','-ranger')) or tag.endswith('-'+c)]:
    start(cls)
    for index,row in enumerate([r for r in cards if r['classId']==cls or r['id'] in shared]):
        for up in [False,True]:play(row,up);total+=1
        if index%20==19:print(tag,cls,index+1,'cards both forms pass',flush=True)
send('abandon')
print(tag+': '+str(total)+' registered/shared-owner card forms complete paid play/pile/identity checks',flush=True)
