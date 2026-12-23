"""Native: Abandon on the main menu settles the heir run with the crowns an in-run abandon pays."""
import hashlib,json,sys,time
from pathlib import Path
from oracle_protocol import call
root=Path(__file__).resolve().parents[1];profile=Path(sys.argv[1]).resolve();tag=sys.argv[2] if len(sys.argv)>2 else 'main-menu-abandon';records=[]
expected=hashlib.sha256((root/'sts2/bin/Release/net9.0/SpireLegacy.dll').read_bytes()).hexdigest()
output=root/'private/sts2-evidence'/('main-menu-abandon-'+tag+'.json');assert not output.exists()
def send(command,**args):
    r=call(profile,dict(command=command,**args),timeout=90,expected_hash=expected);records.append(r)
    output.parent.mkdir(exist_ok=True);output.write_text(json.dumps(records,indent=2));assert r['response']['ok'],r
    return r['response']['result']
def ready():
    deadline=time.monotonic()+45
    while time.monotonic()<deadline:
        if send('state')['phase']=='Play':return
        time.sleep(.1)
    raise TimeoutError('Playable first map fight')
send('trait-speed',value=8)
for cls in ['knight','mage','ranger']:
    for case in ['won-with-gold','played-unfinished']:
        send('start',**{'class':cls,'quick':True,'traits':[],'seed':'SPIRELEGACY-MENU-ABANDON','manorTier':0});ready()
        before=send('lifecycle-state')['profile'];run_id=before['active']['id']
        if case=='won-with-gold':send('crown-gold',gained=75,spent=50,lost=0,stolen=0,returned=0)
        # The native combat-end save is the one the main menu reads; no debug save here.
        p=send('crown-play',upgrade=False,win=case=='won-with-gold')
        floors,gold=(p['earnedFloors'],p['earnedGold'])
        if case=='won-with-gold':assert floors==1 and gold>0,p
        else:assert (floors,gold)==(0,0),p
        r=send('main-menu-abandon')
        assert r['hadSave'] and not r['saveRemains'] and not r['active'],r
        s=send('lifecycle-state');after=s['profile']
        assert s['profile']==s['persisted'],s
        payout=floors*2+gold//25
        # A never-paid family's first payout is at least 67 (first_payout in systems.json).
        if payout and not before['crowns'] and not any(before['manor'].values()):payout=max(payout,67)
        assert after['crowns']==before['crowns']+payout and after['generation']==before['generation']+1,(before,after,p)
        assert after['settledId']==run_id and after['chronicle']['settledRuns'].count(run_id)==1,after
        print(tag,cls,case,'paid',payout,'pass',flush=True)
