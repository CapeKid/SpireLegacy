"""Export the authoring sheets into a reviewable player card catalogue."""
import json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
read=lambda name:json.loads((ROOT/'sheets'/f'{name}.json').read_text())
powers={r['id']:r['summary'] for r in read('power_effects')}
special={r['id']:r['summary'] for r in read('special_effects')}
reactions={r['id']:r for r in read('class_reactions')}
lines=['# Spire Legacy card catalogue','',
       'Each class has 82 rewards on regular (20 common, 36 uncommon, 26 rare), or 85 on public-beta (20 common, 38 uncommon, 27 rare), plus 4 basics, one of them the shared starter Family Motto. The 34 shared family cards count toward every class; five of them add a line for the heir class. Rows marked Public-beta are added only on that branch. Historical cards remain loadable by stable ID. Values below are base cards before inherited traits and combat powers.','']
# X-cost hits read like the card: X+1, 2X+2.
xhits=lambda row:(('X' if row['xHits']==1 else str(row['xHits'])+'X')+('+'+str(row['hits']) if row['hits'] else '')) if row.get('xHits') else str(row['hits'])
members=read('card_pools')+read('branch_cards')
beta={r['cardId'] for r in read('branch_cards')}
for cls in read('classes'):
    pool={r['cardId']:r['scope'] for r in members if r['classId']==cls['id']}
    lines.extend(['## '+cls['name'],'','| Card | Rarity | Type | Energy | Effects |','| --- | --- | --- | ---: | --- |'])
    for row in read('cards'):
        if row['id'] not in pool:continue
        effects=[{'shared':'Shared family card','starter':'Shared starter'}.get(pool[row['id']],'Class unique')]
        if row['id'] in beta:effects.append('Public-beta only')
        if row['damage'] or (row['type']=='ATTACK' and row['special'] in ('none','')):effects.append(str(row['damage'])+' damage'+(' ×'+xhits(row) if row['hits']>1 or row.get('xHits') else '')+(' to all enemies' if row['aoe'] else ''))
        for key,label in [('block','Block'),('draw','draw'),('discard','discard'),('energy','Energy'),('strength','Strength'),('dexterity','Dexterity'),('weak','Weak'),('vulnerable','Vulnerable'),('poison','Poison'),('vigor','next Attack damage'),('thorns','Thorns'),('plated','Plated Armor'),('heal','healing'),('hpLoss','HP cost'),('nextDraw','draw next turn'),('nextEnergy','Energy next turn'),('nextBlock','Block next turn')]:
            if key=='draw' and row['special']=='scry':effects.append(special['scry'].replace('{n}',str(row['specialAmount'])))
            if row[key]:effects.append(str(row[key])+' '+label+(' X times' if key=='block' and row.get('xCost') else '')+(' to all enemies' if row['aoe'] and key in ('weak','vulnerable','poison') else ''))
        if row['power']=='skill_echo':effects.append('After you play 3 Skills in a turn, your next Attack that turn is played twice. Triggers once per turn.')
        elif row['power'] in powers:effects.append(powers[row['power']].replace('!M!',str(row['magic'])))
        if row['power']=='reservoir':effects.append('Overload deals 75% more damage instead of 50% more. Each additional copy played adds 25%.')
        if row['power']=='quiver':effects.append('Hunter Rhythm draws '+str(row['magic'])+' extra card(s).')
        # A blank Knight class line means the special is the Knight line (Challenge, Last Stand).
        knight_special=row['id'] in reactions and not reactions[row['id']]['knight']
        if row['special'] not in ('none','scry') and not (knight_special and cls['id']!='knight'):
            text=special[row['special']].replace('{n}',str(row['specialAmount'])).replace('{v}',str(row['specialAmount']))
            if row['special'] in ('block_damage','chain_damage'):
                text=text.rstrip('.')+(' to all enemies' if row['aoe'] else '')+(' '+str(row['hits'])+' times' if row['hits']>1 else '')+'.'
            effects.append(text)
        if row['id'] in reactions and reactions[row['id']][cls['id']]:
            reaction=reactions[row['id']]
            effects.append(cls['name']+': '+reaction[cls['id']].replace('{n}',str(reaction[cls['id']+'Amount'])))
        for key,label in [('retain','Retain'),('ethereal','Ethereal'),('innate','Innate'),('exhaust','Exhaust')]:
            if row[key]:effects.append(label)
        if row.get('upgradeInnate'):effects.append('Upgrade: Innate')
        if row.get('upgradeHits'):effects.append('Upgrade: +'+str(row['upgradeHits'])+' hit(s)')
        if row.get('upgradeRetain'):effects.append('Upgrade: Retain')
        if row.get('upgradeNoExhaust'):effects.append('Upgrade: no longer Exhausts')
        if row.get('upgradeNoEthereal'):effects.append('Upgrade: no longer Ethereal')
        if row.get('upgradePower') in powers:effects.append('Upgrade: '+powers[row['upgradePower']].replace('!M!',str(row['magic']+row.get('upgradeMagic',0))))
        lines.append('| '+row['name']+' | '+row['rarity'].title()+' | '+row['type'].title()+' | '+('X' if row.get('xCost') else str(row['cost']))+' | '+'; '.join(effects)+' |')
    lines.append('')
(ROOT/'docs/card-catalogue.md').write_text('\n'.join(lines).rstrip()+'\n',encoding='utf-8')
print('Exported',len({r['cardId'] for r in members}),'active cards across three pools')
