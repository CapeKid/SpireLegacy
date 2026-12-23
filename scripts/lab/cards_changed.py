"""Print the whenCardsChanged suites (suites.json) whose cards or effects changed since a commit.

A suite counts as changed when one of its cards has a different row in the card sheets, or when a line added
or removed in sts2/ or the effect sheets names one of its ids. Uncommitted edits to tracked files count too.
"""
import json, re, subprocess, sys
from pathlib import Path

root = Path(__file__).resolve().parents[2]
base = sys.argv[1]
suites = json.loads((root/'scripts/lab/suites.json').read_text(encoding='utf-8'))

def git(*args):
    return subprocess.run(['git', '-C', str(root), *args], check=True, capture_output=True).stdout.decode('utf-8', 'replace')

ids = set()
for sheet in ['cards', 'class_reactions', 'special_effects', 'power_effects']:
    path = f'sheets/{sheet}.json'
    old = {r['id']: r for r in json.loads(git('show', f'{base}:{path}'))}
    new = {r['id']: r for r in json.loads((root/path).read_text(encoding='utf-8'))}
    ids |= {i for i in old.keys() | new.keys() if old.get(i) != new.get(i)}
diff = git('diff', '-U0', base, '--', 'sts2/Native', 'sts2/Core')
lines = [l[1:] for l in diff.splitlines() if l[:1] in '+-' and not l.startswith(('+++', '---'))]
ids |= set(re.findall(r'\w+', '\n'.join(lines)))
scripts = set(git('diff', '--name-only', base, '--', 'scripts').split())
for name, tokens in suites['whenCardsChanged'].items():
    own = {'scripts/'+check['script'] for check in suites['suites'][name]}
    if tokens and (ids & set(tokens) or own & scripts):
        print(name)
