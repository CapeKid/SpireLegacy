"""Gameplay expectations for #55 native receipts, independent of runtime hook claims."""
def relic_effect(cls, r):
    assert r['roundTrip'] and r['counter'] in range(4), r
    if r.get('verified'):
        assert r['cls'] == cls and (r['key'] in {'scholar_bookmark', 'trail_compass'} or r['CombatClaimed'] and r['counter'] == 0), r
        assert bool(r['bookmark']) == (r['key'] == 'scholar_bookmark'), r
        return
    key, up, plays = r['key'], r['up'], r['plays']
    blocks = [p['block'] for p in plays]
    draws = [p['draw'] for p in plays]
    if key == 'training_dummy': assert blocks == [0, 0] and [p['vigor'] for p in plays] == [1, 0], r
    elif key == 'threadbound_ledger': assert draws == [1, 0], r
    else: raise AssertionError(key)
    assert r['TriggerTurn'] == r['turn'] and r['counter'] == 0, r

def potion_effect(cls, r):
    assert r['completed'] and r['hpChange'] == r['energyChange'] == 0, r
    block, draw = r['blockChange'], r['handChange']
    if r['key'] == 'borrowed_breath': assert (block, draw) == (6, 1), r
    elif r['key'] == 'briar_vial':
        assert (block, draw) == (0, 0), r
        powers = {p['id']: p['amount'] for p in r['enemyPowers']}
        assert powers['POWER.POISON_POWER'] == 4 and powers['POWER.WEAK_POWER'] == 1, r
    else:
        assert (block, draw) == {'knight': (8, 0), 'mage': (0, 1), 'ranger': (0, 2)}[cls], r
        powers = {p['id']: p['amount'] for p in r['powers']}
        if cls == 'mage': assert r['charges'] == 2, r
        else: assert powers['POWER.VIGOR_POWER'] == (2 if cls == 'knight' else 3), r
