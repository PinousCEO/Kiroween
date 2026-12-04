"""Check the monitor courtyard's serialized Unity dependencies without opening Unity."""

import argparse
from pathlib import Path
import re
import sys
import zipfile


ASSETS = Path(__file__).resolve().parents[1] / "BlackGate/Assets/BlackGate"
TEXTURES = (
    "Floor.jpg", "FloorRelief.png", "Wall.jpg", "WallRelief.png",
    "Carving.jpg", "CarvingRelief.png", "Sky.jpg", "Lunar.jpg",
)
SHADERS = ("CourtSurface", "MoonFair", "CourtWicks")


def read_catalog(path):
    contents = path.read_text(encoding="utf-8-sig")
    entries = {}
    for key, reference in re.findall(r"(?m)^\s*- key: ([^\n]+)\n\s*asset: (\{[^\n]+\})", contents):
        guid = re.search(r"\bguid: ([0-9a-f]{32})\b", reference)
        key = key.strip()
        if key in entries:
            raise ValueError(f"{path.name}: duplicate key {key}")
        entries[key] = guid.group(1) if guid else None
    if not entries:
        raise ValueError(f"{path.name}: no serialized catalog entries found")
    return entries


def check(assets, apk=None):
    art = assets / "Art"
    pc = read_catalog(art / "CatalogPC.asset")
    quest = read_catalog(art / "CatalogQuest.asset")
    errors = []
    if apk is not None:
        with zipfile.ZipFile(apk) as archive:
            entries = set(archive.namelist())
        if "assets/bin/Data/globalgamemanagers" not in entries or not any(
            re.fullmatch(r"assets/bin/Data/[a-f0-9]{32}", entry) for entry in entries
        ):
            errors.append(f"{apk}: expected Unity APK with GUID-named player data")
    files = {f"court/{Path(name).stem}": art / "CourtStone" / name for name in TEXTURES}
    files.update({f"shader/BlackGate/{name}": assets / "Shaders" / f"{name}.shader" for name in SHADERS})
    for key, file in files.items():
        meta = Path(str(file) + ".meta")
        if not file.is_file() or not meta.is_file():
            errors.append(f"{key}: missing {file.name} or its Unity .meta")
            continue
        importer = meta.read_text(encoding="utf-8-sig")
        guid = re.search(r"(?m)^guid: ([0-9a-f]{32})$", importer)
        if not guid or pc.get(key) != guid.group(1):
            errors.append(f"{key}: CatalogPC.asset must reference {file.name}'s GUID")
        if apk is not None and guid and key.startswith("court/") and f"assets/bin/Data/{guid.group(1)}" in entries:
            errors.append(f"{apk}: contains monitor-only map {file.name}")
        if file.stem.endswith("Relief") and not re.search(r"(?m)^\s*sRGBTexture: 0$", importer):
            errors.append(f"{file.name}: packed relief must be imported as linear data")
    for key in quest:
        if key.startswith("court/"):
            errors.append(f"CatalogQuest.asset: monitor-only map {key}")
    return errors


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--apk", type=Path, help="also check the packaged Android player data for monitor-only maps")
    args = parser.parse_args()
    try:
        problems = check(ASSETS, args.apk)
    except (OSError, ValueError, zipfile.BadZipFile) as error:
        problems = [str(error)]
    if problems:
        print("\n".join(problems), file=sys.stderr)
        sys.exit(1)
    print("Courtyard asset bindings OK: 8 monitor maps, 3 shader references, linear relief, no court maps in Quest catalog.")
    if args.apk is not None:
        print(f"Quest package checked: none of the 8 monitor map GUIDs found in {args.apk}.")
