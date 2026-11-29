"""Pinned BaseLib release files: the NuGet package plus the compatibility helper only shipped on GitHub."""
import hashlib,io,urllib.request,zipfile
from pathlib import Path
VERSION='3.4.8'
URL=f'https://github.com/Alchyr/BaseLib-StS2/releases/download/v{VERSION}/BaseLib.v{VERSION}.zip'
SHA256='ad30d8aa4dee8e5d31150ab75eae6e6b927fa83ce30af93f4b2a144c3b09f82f'
NAMES=('BaseLib.dll','BaseLib.json','BaseLib.pck','BaseLibCompatibilityHelper.dll','BaseLibCompatibilityHelper.json')
CACHE=Path.home()/'.cache/spirelegacy'/f'BaseLib.v{VERSION}.zip'

def files(archive=None):
    """Return the flat mods/BaseLib payload, downloading the pinned release once if needed."""
    path=Path(archive) if archive else CACHE
    if not path.is_file():
        if archive:raise FileNotFoundError(path)
        data=urllib.request.urlopen(URL,timeout=60).read()
        if hashlib.sha256(data).hexdigest()!=SHA256:raise ValueError('BaseLib release checksum mismatch')
        path.parent.mkdir(parents=True,exist_ok=True);path.write_bytes(data)
    data=path.read_bytes()
    if hashlib.sha256(data).hexdigest()!=SHA256:raise ValueError('BaseLib release checksum mismatch: '+str(path))
    with zipfile.ZipFile(io.BytesIO(data)) as z:
        if sorted(z.namelist())!=sorted(NAMES):raise ValueError('Unexpected BaseLib release layout')
        return {name:z.read(name) for name in NAMES}
