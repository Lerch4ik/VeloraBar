"""Build the portable bundle and the separate beta 128 compatibility asset."""
import hashlib
from pathlib import Path
import re
from zipfile import ZipFile, ZIP_DEFLATED

root = Path(__file__).resolve().parents[1]
source, build, dist = root / "Source", root / "bin", root / "dist"
dist.mkdir(exist_ok=True)
core = (source / "App/Core.cs").read_text(encoding="utf-8-sig")
update = (source / "Updates/UpdatePackage.cs").read_text(encoding="utf-8-sig")
version = int(re.search(r'const int Build\s*=\s*(\d+)', update)[1])
files = re.search(r'var files=new\[\]\{([^}]*)\}', core)[1]
runtime = {name: (build / name).read_bytes() for name in re.findall(r'"([^"]+)"', files)}
if f"beta {version}" not in runtime["README.txt"].decode("utf-8-sig"):
    raise ValueError("Update Docs/QuickStart.txt and rebuild")


def pack(filename, payload):
    target = dist / filename
    with ZipFile(target, "w", ZIP_DEFLATED, compresslevel=9) as archive:
        for name, data in payload.items():
            archive.writestr("VeloraBar/" + name, data)
    with ZipFile(target) as archive:
        if archive.testzip() or len(archive.namelist()) != len(payload):
            raise ValueError("Invalid archive")
    print(target.name, hashlib.sha256(target.read_bytes()).hexdigest())


pack("VeloraBar-Portable.zip", runtime)
# beta 128 requests this exact name and extracts a fixed list of flat paths.
legacy = {Path(name).name: data for name, data in runtime.items()}
legacy["Start.cmd"] = (root / "Scripts/Start.cmd").read_bytes()
for name in legacy:
    if name.endswith(".cmd"):
        legacy[name] = legacy[name].replace(b"%~dp0..", b"%~dp0")
legacy["README.txt"] = legacy["README.txt"].replace(b"Tools\\", b"")
pack(f"VeloraBar-Win11-v1.0-beta{version}.zip", legacy)
