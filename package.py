"""Package an already built Windows release using the same file list as Install.cmd."""
import hashlib
from pathlib import Path
import re
from zipfile import ZipFile, ZIP_DEFLATED

root = Path(__file__).resolve().parent
def read(name):
    return (root / name).read_text(encoding="utf-8-sig")

version = int(re.search(r'const int Build\s*=\s*(\d+)', read("UpdatePackage.cs"))[1])
files = re.search(r'var files=new\[\]\{([^}]*)\}', read("Core.cs"))[1]
names = re.findall(r'"([^"]+)"', files) + ["Install.cmd"]
payload = {name: (root / name).read_bytes() for name in names}
for path in [*sorted(root.glob("*.cs")), root / "Build.cmd"]:
    payload["Source/" + path.name] = path.read_bytes()
payload["SHA256.txt"] = "".join(
    f"{hashlib.sha256(data).hexdigest()}  {name}\r\n" for name, data in payload.items()
).encode()
target = root / f"VeloraBar-Win11-v1.0-beta{version}.zip"
with ZipFile(target, "w", ZIP_DEFLATED, compresslevel=9) as z:
    for name, data in payload.items():
        z.writestr("VeloraBar/" + name, data)
with ZipFile(target) as z:
    assert z.testzip() is None
print(target, hashlib.sha256(target.read_bytes()).hexdigest())
