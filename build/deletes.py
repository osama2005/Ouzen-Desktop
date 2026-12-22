"""Write an exact uninstall list. Never recursively delete the install folder."""
import sys
from pathlib import Path
payload=Path(sys.argv[1]).resolve(strict=True)
dirs=[]
files=[]
for file in payload.rglob("*"):
    assert not file.is_symlink()
    name=str(file.relative_to(payload)).replace("/","\\")
    assert not any(c in name for c in '$"\r\n*?')
    if file.is_dir():dirs.append(name)
    else:files.append(name)
with open(sys.argv[2],'w',encoding='utf-8-sig') as f:
    for s in sorted(files):f.write('Delete "$INSTDIR\\'+s+'"\n')
    for s in sorted(dirs,key=len,reverse=True):f.write('RMDir "$INSTDIR\\'+s+'"\n')
