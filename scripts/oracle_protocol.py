"""Correlated local oracle transport; timed-out mutations must never be retried."""
import json,os,time,uuid
from pathlib import Path
if not __debug__:raise RuntimeError('Native checks require Python assertions; do not use -O or PYTHONOPTIMIZE.')

def _signature(path):
    try:s=os.stat(path)
    except OSError:return None
    return s.st_ino,s.st_mtime_ns,s.st_size

_log={'offset':0,'loading':False}
def _wait_for_menu_assets(limit=30):
    # Starting a run while the menu's 'Common' assets still load occasionally deadlocks the game's threaded loader:
    # neither load ever completes. The lab runner passes the game log so the next command can wait for that load.
    # This covers a game's first start. A "start" or "resume" during a run returns to the menu and loads inside one
    # bridge command, so those loads still overlap.
    path=os.environ.get('HEIR_GAME_LOG')
    if not path:return
    deadline=time.monotonic()+limit
    while True:
        try:
            with open(path,'rb') as log:log.seek(_log['offset']);text=log.read()
        except OSError:return
        text=text[:text.rfind(b'\n')+1];_log['offset']+=len(text)
        started=text.rfind(b"Preloading 'Common' assets...");done=text.rfind(b"Preloading 'Common' Complete")
        if started!=done:_log['loading']=started>done
        if not _log['loading'] or time.monotonic()>=deadline:return
        time.sleep(.05)

def call(profile,request,timeout=60,expected_hash=None):
    expected_hash=expected_hash or os.environ.get('HEIR_EXPECTED_DLL_SHA256')
    profile=Path(profile).resolve()
    if not profile.is_relative_to((Path(__file__).resolve().parents[1]/'private').resolve()):raise ValueError('Oracle profile must stay in the private workspace.')
    request=dict(request);request.setdefault('requestId',uuid.uuid4().hex)
    if uuid.UUID(request['requestId']).hex!=request['requestId']:raise ValueError('Invalid request ID.')
    profile.mkdir(parents=True,exist_ok=True)
    lock=profile/'oracle-client.lock';descriptor=os.open(lock,os.O_CREAT|os.O_EXCL|os.O_WRONLY);os.close(descriptor)
    pending=None
    try:
        _wait_for_menu_assets()
        target=profile/'request.json'
        if target.exists():raise RuntimeError('An oracle command is pending; refusing to overwrite it.')
        response=profile/'response.json'
        # Windows cannot replace a file while it is open here, and the game drops a reply after five blocked tries.
        # So the reply is opened only when it has changed; stat does not block the game.
        seen=_signature(response)
        for attempt in range(5):
            try:prior=json.loads(response.read_text(encoding='utf-8'));break
            except (FileNotFoundError,json.JSONDecodeError):prior={};seen=None;break
            except PermissionError:
                if attempt==4:raise
                time.sleep(.05)
        if prior.get('requestId')==request['requestId']:raise RuntimeError('Request ID was already answered; never replay a completed mutation.')
        pending=profile/(request['requestId']+'.pending')
        pending.write_text(json.dumps(request),encoding='utf-8');os.replace(pending,target)
        deadline=time.monotonic()+timeout
        while time.monotonic()<deadline:
            current=_signature(response)
            if current is None or current==seen:time.sleep(.005);continue
            try:reply=json.loads(response.read_text(encoding='utf-8'))
            except (FileNotFoundError,json.JSONDecodeError,PermissionError):time.sleep(.005);continue
            seen=current
            if reply.get('requestId')!=request['requestId']:time.sleep(.005);continue
            if expected_hash and reply.get('metadata',{}).get('dllSha256')!=expected_hash:raise RuntimeError('Oracle loaded a stale or unexpected DLL.')
            if os.environ.get('HEIR_ORACLE_TIMING'):
                with open(os.environ['HEIR_ORACLE_TIMING'],'a',encoding='utf-8') as log:log.write(f"{request['command']}\t{time.monotonic()-deadline+timeout:.3f}\n")
            return dict(request=request,response=reply)
        raise TimeoutError('Oracle response timed out; inspect logs/receipts. Never automatically retry this mutation.')
    finally:
        if pending is not None:pending.unlink(missing_ok=True)
        lock.unlink(missing_ok=True)

def assert_checks(actual,expected):
    if actual!=expected:raise AssertionError(f'Oracle invariants differ: expected {expected!r}, got {actual!r}')
