"""Native: the mod must install every patch with test mode off, as in a player's game (3.0.8 failed only there)."""
import os,sys
from pathlib import Path
from oracle_protocol import call
profile=Path(sys.argv[1]).resolve()
r=call(profile,dict(command='compat-player-startup'),timeout=120,expected_hash=os.environ['HEIR_EXPECTED_DLL_SHA256'])['response']
assert r['ok'],r
assert r['result']['matchesLab'],r['result']
print('player startup passed:',r['result'],flush=True)
