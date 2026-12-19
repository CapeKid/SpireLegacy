"""Flag reward cards in one class pool that play almost the same, or where a rarer card is no better.

Three rules, per class pool (regular plus public-beta cards), same card type, basics excluded:
1. Near-duplicate: stat distance at or below NEAR. A class line on only one card counts as 1.
2. Same-rarity clone: same rarity and the same special or power, distance at or below CLONE.
3. Rarity inversion: a lower-rarity card with the same special and power is at least as good on every stat,
   and either strictly better on one, or equal while the rarer card has no extra class line.
Static stats cannot see value per Energy or conditional payoffs, so playtests still decide close calls.

Run from preflight. Standalone: python scripts/near_duplicates.py [--report] [--sheets DIR]
"""
import itertools
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RANK = {'COMMON': 1, 'UNCOMMON': 2, 'RARE': 3}
# Approved near-duplicates (rule 1 only; clones and inversions always fail). Key is the sorted id pair.
ALLOWED = {
    ('banner_volley', 'knight_sweeping_edge'): 'Same base stats on purpose; Banner Volley adds 3 Vigor per play for Knight (Seth, 2026-11-28; Vigor in 1.0.84).',
}
# Pairs where the rarer card's printed stats lose but its class line adds conditional damage the check can't score.
OUTCLASSED_OK = {
    ('birthright', 'fireball'): 'Mage Birthright: 12 base plus 5 per Arcane Charge (max 3) and never loses a charge or Overloads; beats Fireball from 1 charge (Seth, 2026-12-19, 2.0.22).',
}
NEAR = 1.0
CLONE = 1.5
IGNORED = {'id', 'name', 'classId', 'rarity', 'asset', 'art'}
KIND = {'type', 'power', 'special', 'upgradePower'}  # a different mechanic, scored as a big difference
GOOD = ('block', 'draw', 'energy', 'strength', 'dexterity', 'weak', 'vulnerable', 'poison', 'vigor', 'thorns',
        'plated', 'heal', 'nextEnergy', 'nextDraw', 'nextBlock', 'magic', 'specialAmount', 'upgradeDamage',
        'upgradeBlock', 'upgradeMagic', 'upgradeSpecial', 'aoe', 'retain', 'innate', 'upgradeCost')
BAD = ('cost', 'hpLoss', 'exhaust', 'ethereal')


def load(directory=ROOT / 'sheets'):
    read = lambda name: json.loads((Path(directory) / f'{name}.json').read_text(encoding='utf-8-sig'))
    return {name: read(name) for name in ('cards', 'card_pools', 'branch_cards', 'class_reactions')}


def line(reactions, card, cls):
    row = reactions.get(card['id'])
    return (row[cls], row[cls + 'Amount']) if row else None


def distance(a, b, la, lb):
    score = 1 if la != lb else 0
    for field in a.keys() | b.keys():
        x, y = a.get(field), b.get(field)
        if field in IGNORED or x == y: continue
        if field in KIND: score += 3
        elif isinstance(x, bool) or isinstance(y, bool): score += 1
        else: score += min(abs((x or 0) - (y or 0)) / max(abs(x or 0), abs(y or 0), 1), 1)
    return score


def dominates(low, high, l_low, l_high):
    """True if the lower-rarity card is at least as good as the rarer one on every stat."""
    total = lambda c: c['damage'] * c['hits']
    if total(low) < total(high) or any(low[f] < high[f] for f in GOOD) or any(low[f] > high[f] for f in BAD): return False
    better = total(low) > total(high) or any(low[f] > high[f] for f in GOOD) or any(low[f] < high[f] for f in BAD)
    return better or not l_high or l_high == l_low


def find(sheets):
    cards = {r['id']: r for r in sheets['cards']}
    reactions = {r['id']: r for r in sheets['class_reactions']}
    members = sheets['card_pools'] + sheets.get('branch_cards', [])
    found = {}
    for cls in sorted({m['classId'] for m in members}):
        pool = sorted({m['cardId'] for m in members if m['classId'] == cls and cards[m['cardId']]['rarity'] in RANK})
        for x, y in itertools.combinations(pool, 2):
            a, b = cards[x], cards[y]
            if a['type'] != b['type']: continue
            la, lb = line(reactions, a, cls), line(reactions, b, cls)
            score = distance(a, b, la, lb)
            problems = []
            if score <= NEAR: problems.append(f'near-duplicate (distance {score:.2f})')
            elif (a['rarity'] == b['rarity'] and score <= CLONE
                  and ((a['special'] == b['special'] != 'none') or (a['power'] == b['power'] != 'none'))):
                problems.append(f'same-rarity clone of one mechanic (distance {score:.2f})')
            if a['power'] == b['power'] and a['special'] == b['special']:
                for low, high, l_low, l_high in ((a, b, la, lb), (b, a, lb, la)):
                    if RANK[low['rarity']] < RANK[high['rarity']] and dominates(low, high, l_low, l_high):
                        problems.append(f"{high['name']} ({high['rarity'].title()}) is no better than {low['name']} ({low['rarity'].title()})")
            if problems:
                found.setdefault((x, y), {'classes': [], 'problems': problems, 'score': score})['classes'].append(cls)
    return found


def errors(sheets):
    found = find(sheets)
    out = []
    for pair, v in sorted(found.items()):
        problems = [p for p in v['problems'] if not (pair in ALLOWED and p.startswith('near-duplicate'))
                    and not (pair in OUTCLASSED_OK and ' is no better than ' in p)]
        if problems:
            out.append(f"Card similarity {'/'.join(v['classes'])}: {pair[0]} vs {pair[1]}: {'; '.join(problems)}. "
                       'Differentiate them, or for a near-duplicate add the pair to ALLOWED in scripts/near_duplicates.py with the reason.')
    out += [f'Card similarity: stale ALLOWED entry {pair}' for pair in ALLOWED
            if not any(p.startswith('near-duplicate') for p in found.get(pair, {}).get('problems', []))]
    out += [f'Card similarity: stale OUTCLASSED_OK entry {pair}' for pair in OUTCLASSED_OK
            if not any(' is no better than ' in p for p in found.get(pair, {}).get('problems', []))]
    return out


if __name__ == '__main__':
    import argparse
    parser = argparse.ArgumentParser()
    parser.add_argument('--sheets', default=ROOT / 'sheets')
    parser.add_argument('--report', action='store_true', help='also list the closest pairs that pass')
    args = parser.parse_args()
    sheets = load(args.sheets)
    if args.report:
        cards = {r['id']: r for r in sheets['cards']}
        reactions = {r['id']: r for r in sheets['class_reactions']}
        members = sheets['card_pools'] + sheets.get('branch_cards', [])
        rows = set()
        for cls in sorted({m['classId'] for m in members}):
            pool = sorted({m['cardId'] for m in members if m['classId'] == cls and cards[m['cardId']]['rarity'] in RANK})
            for x, y in itertools.combinations(pool, 2):
                if cards[x]['type'] == cards[y]['type']:
                    rows.add((round(distance(cards[x], cards[y], line(reactions, cards[x], cls), line(reactions, cards[y], cls)), 2), x, y))
        for row in sorted(rows)[:15]: print(*row)
    problems = errors(sheets)
    print('\n'.join(problems) or 'No near-duplicate or rarity-inverted reward cards.')
    raise SystemExit(1 if problems else 0)
