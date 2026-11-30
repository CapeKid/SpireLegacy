"""Dump every Ancient card (native and Heir) with base and upgraded rules text; pass a private lab profile and an output path."""
import json,sys
from oracle_protocol import call
from pathlib import Path
root=Path(__file__).resolve().parents[1];profile=(root/sys.argv[1]).resolve()
if not profile.is_relative_to((root/"private").resolve()): raise SystemExit("Use an isolated private lab profile.")
reply=call(profile,dict(command='ancient-catalog'),timeout=90)['response']
assert reply['ok'],reply
out=Path(sys.argv[2]);out.write_text(json.dumps(reply['result'],indent=1,ensure_ascii=False),encoding='utf-8')
print(len(reply['result']),'ancient cards ->',out)
