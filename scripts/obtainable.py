"""Which cards a new climb can still offer. Retired cards stay in the sheets for old saves and get no in-game tests."""
import json
from pathlib import Path

sheets = Path(__file__).resolve().parents[1]/'sheets'


def obtainable_ids():
    """Ids in a card pool or branch, plus Basic, Ancient and Token cards."""
    load = lambda name: json.loads((sheets/f'{name}.json').read_text(encoding='utf-8'))
    pooled = {r['cardId'] for r in load('card_pools') + load('branch_cards')}
    return pooled | {r['id'] for r in load('cards') if r['rarity'] in ('BASIC', 'ANCIENT', 'TOKEN')}
