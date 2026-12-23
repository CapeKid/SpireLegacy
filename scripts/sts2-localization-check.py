"""#216: every base-game language loads the mod's own translation table, with matching fonts."""
import json, os, shutil, sys, time
from pathlib import Path
from oracle_protocol import call
sys.stdout.reconfigure(encoding="utf-8")

profile = Path(sys.argv[1])
root = Path(__file__).resolve().parents[1]
records = []

def send(command, **args):
    record = call(profile, dict(command=command, **args), timeout=180,
                  expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])
    records.append(record)
    (profile/'localization-receipts.json').write_text(json.dumps(records, indent=2, ensure_ascii=False), encoding='utf-8')
    assert record['response']['ok'], record
    return record['response']['result']

english = send('localization', language='eng')
assert english['Language'] == 'eng', english
# #246: the co-op ping and lethal-event lines exist for the Heir, beside a native character for reference.
heir_lines = {"alive": "The family is waiting.", "dead": "The line endures...", "eventDeath": "This heir isn't finished yet."}
heir_dialogue, native_dialogue = english['dialogue']
assert {k: heir_dialogue[k] for k in heir_lines} == heir_lines, heir_dialogue
assert all(native_dialogue[k] and '.' in native_dialogue[k] and 'endTurnPing' not in native_dialogue[k] for k in heir_lines), native_dialogue
print(f"Dialogue: Heir {heir_dialogue} · native {native_dialogue}", flush=True)
files = sorted(p.stem for p in (root/'sts2'/'Localization').glob('*.json'))
assert len(files) == 16, files
try:
    for lang in files:
        table = json.loads((root/'sts2'/'Localization'/f'{lang}.json').read_text(encoding='utf-8'))
        values = set(table.values())
        r = send('localization', language=lang)
        assert r['Language'] == lang, (lang, r['Language'])
        titles = [c['title'] for c in r['cards']]
        translated = [t for t, e in zip(titles, english["cards"]) if t != e["title"]]
        assert all(t in values for t in titles), (lang, [t for t in titles if t not in values][:5])
        assert len(translated) >= 0.7 * len(titles), (lang, len(translated), len(titles))
        rules = [c['rules'] for c in r['cards']]
        assert sum(a != b['rules'] for a, b in zip(rules, english['cards'])) >= 0.9 * len(rules), lang
        assert not any('!M!' in x or '{n}' in x or '{v}' in x or 'LocException' in x for x in rules), (lang, [x for x in rules if '!M!' in x or '{n}' in x][:3])
        for field in ('character', 'relic', 'potion', 'prompt'):
            assert r[field] != english[field], (lang, field, r[field])
        assert all(a != b for a, b in zip(r['ending'], english['ending'])), (lang, r['ending'])
        for key in heir_lines:
            line = r['dialogue'][0][key]
            assert line != heir_lines[key] and line in values, (lang, key, line)
        print(f"{lang}: {len(titles)} cards, {len(translated)} titles translated · {r['character']} · {r['relic']} · {r['cards'][0]['title']}: {r['cards'][0]['rules'][:60]}", flush=True)
        send('select')
        time.sleep(2)  # let the screen fade in before the font capture
        shot = send('screenshot'); assert shot['error'] == 'Ok', shot
        shutil.copy(shot['path'], profile/f'select-{lang}.png')
finally:
    send('localization', language='eng')
print('All 16 non-English languages load translated card, character, relic, potion, prompt, ending and co-op dialogue text.')
