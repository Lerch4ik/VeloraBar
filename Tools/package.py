"""Package an already built Windows release using the same file list as Install.cmd."""
import hashlib
from pathlib import Path
import re
from zipfile import ZipFile, ZIP_DEFLATED

root = Path(__file__).resolve().parents[1]
source = root / "Source"
build = root / "bin"
dist = root / "dist"

def read(name):
    return (source / name).read_text(encoding="utf-8-sig")

version = int(re.search(r'const int Build\s*=\s*(\d+)', read("Updates/UpdatePackage.cs"))[1])
files = re.search(r'var files=new\[\]\{([^}]*)\}', read("App/Core.cs"))[1]
names = re.findall(r'"([^"]+)"', files) + ["Install.cmd"]
payload = {name: (build / name).read_bytes() for name in names}
for path in [*sorted(source.rglob("*.cs")), source / "Build.cmd"]:
    payload[path.relative_to(root).as_posix()] = path.read_bytes()
payload["SHA256.txt"] = "".join(
    f"{hashlib.sha256(data).hexdigest()}  {name}\r\n" for name, data in payload.items()
).encode()
dist.mkdir(exist_ok=True)
target = dist / f"VeloraBar-Win11-v1.0-beta{version}.zip"
with ZipFile(target, "w", ZIP_DEFLATED, compresslevel=9) as z:
    for name, data in payload.items():
        z.writestr("VeloraBar/" + name, data)
with ZipFile(target) as z:
    assert z.testzip() is None
print(target, hashlib.sha256(target.read_bytes()).hexdigest())
