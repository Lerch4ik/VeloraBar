"""Build the portable Windows release alongside the NSIS installer."""
import hashlib
from pathlib import Path
import re
from zipfile import ZipFile, ZIP_DEFLATED

root = Path(__file__).resolve().parents[1]
source, build, dist = root / "Source", root / "bin", root / "dist"
dist.mkdir(exist_ok=True)
core = (source / "App/Core.cs").read_text(encoding="utf-8-sig")
update = (source / "Updates/UpdatePackage.cs").read_text(encoding="utf-8-sig")
version = re.search(r'const string CurrentVersion\s*=\s*"([0-9.]+)"', update)[1]
if not re.fullmatch(r"(?:0|[1-9][0-9]*)\.[0-9]\.[0-9]", version):
    raise ValueError("Use one digit for minor and patch versions. After 1.3.9 use 1.4.0.")
files = re.search(r'var files=new\[\]\{([^}]*)\}', core)[1]
runtime = {name: (build / name).read_bytes() for name in re.findall(r'"([^"]+)"', files)}
if version not in runtime["README.txt"].decode("utf-8-sig").splitlines()[0]:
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
