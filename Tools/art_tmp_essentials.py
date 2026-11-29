"""Copy the installed TMP settings, renderer and their dependency closure, preserving Unity GUIDs."""
from pathlib import Path, PurePosixPath
import re
import tarfile


ROOT = Path(__file__).resolve().parents[1]
PREFIX = "Assets/TextMesh Pro"
package = next((ROOT / "Library/PackageCache").glob("com.unity.ugui@*/Package Resources/TMP Essential Resources.unitypackage"))
with tarfile.open(package) as source:
    entries = {}
    for member in source.getmembers():
        if not member.name.endswith("/pathname"):
            continue
        name = source.extractfile(member).read().decode("utf-8")
        if name != PREFIX and not name.startswith(PREFIX + "/"):
            raise ValueError(name)
        if ".." in PurePosixPath(name).parts:
            raise ValueError(name)
        entries[name] = member.name.split("/")[0]
    names = {guid: name for name, guid in entries.items()}
    queue = [PREFIX + suffix for suffix in ("/Resources/TMP Settings.asset", "/Shaders/TMP_SDF-Mobile.shader",
                                            "/Fonts/LiberationSans - OFL.txt")]
    seen = set()
    members = set(source.getnames())
    while queue:
        name = queue.pop()
        if name in seen:
            continue
        seen.add(name)
        key = entries[name]
        asset = ROOT / name
        for suffix, target in (("asset", asset), ("asset.meta", Path(str(asset) + ".meta"))):
            member = key + "/" + suffix
            if member not in members:
                continue
            data = source.extractfile(member).read()
            target.parent.mkdir(parents=True, exist_ok=True)
            if target.exists() and target.read_bytes() != data:
                raise FileExistsError(f"Refusing to replace a customized asset: {target}")
            if not target.exists():
                target.write_bytes(data)
            if suffix != "asset":
                continue
            for guid in re.findall(rb"guid: ([0-9a-f]{32})", data):
                if guid.decode() in names:
                    queue.append(names[guid.decode()])
            for include in re.findall(rb'#include\s+"([^"]+)"', data):
                dependency = str(PurePosixPath(name).parent / include.decode())
                if dependency in entries:
                    queue.append(dependency)
        parent = str(PurePosixPath(name).parent)
        if parent in entries:
            queue.append(parent)
    print(f"Verified {len(seen)} TMP entries from the installed uGUI package.")
